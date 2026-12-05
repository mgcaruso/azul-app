using Azul.Api.Common.Exceptions;
using Azul.Api.Common.Search;
using Azul.Api.Data;
using Azul.Api.DTOs.Suggestions;
using Azul.Api.Entities;
using Azul.Api.Services.Offerings;
using Microsoft.EntityFrameworkCore;

namespace Azul.Api.Services.Suggestions;

public class OfferingSuggestionService(
    AppDbContext dbContext,
    ILogger<OfferingSuggestionService> logger) : IOfferingSuggestionService
{
    private const int SimilarOfferingsLimit = 5;
    // pg_trgm similarity (0 to 1) from which an offering is shown as similar. 0.3 is the extension's own default.
    private const double SimilarityThreshold = 0.3;
    private const int MaxKeywordLength = 50;
    private const int MaxKeywords = 20;

    // POST /api/offering-suggestions
    public async Task CreateAsync(Guid? userId, OfferingSuggestionCreateDto dto)
    {
        dbContext.OfferingSuggestions.Add(new OfferingSuggestion
        {
            Text = OfferingSuggestionText.Clean(dto.Text),
            NormalizedText = OfferingSuggestionText.Normalize(dto.Text),
            UserId = userId,
            Status = OfferingSuggestionStatus.Pending,
            CreatedAt = DateTime.UtcNow
        });
        await dbContext.SaveChangesAsync();
    }

    // GET /api/admin/offering-suggestions: pending suggestions grouped by normalized text, the most requested first.
    public async Task<List<OfferingSuggestionGroupDto>> GetGroupsAsync()
    {
        var rows = await dbContext.OfferingSuggestions
            .Where(s => s.Status == OfferingSuggestionStatus.Pending)
            .Select(s => new
            {
                s.NormalizedText,
                s.Text,
                s.ProviderId,
                ProviderName = s.Provider == null ? null : s.Provider.DisplayName,
                ProviderHasOfferings = s.Provider != null && s.Provider.Offerings.Any()
            })
            .ToListAsync();

        var groups = rows
            .GroupBy(r => r.NormalizedText)
            .Select(g => new OfferingSuggestionGroupDto
            {
                NormalizedText = g.Key,
                Text = g.GroupBy(r => r.Text)
                    .OrderByDescending(t => t.Count())
                    .ThenBy(t => t.Key, StringComparer.Ordinal)
                    .First().Key,
                Count = g.Count(),
                Providers = g.Where(r => r.ProviderId != null)
                    .DistinctBy(r => r.ProviderId)
                    .OrderBy(r => r.ProviderName, StringComparer.OrdinalIgnoreCase)
                    .ThenBy(r => r.ProviderId)
                    .Select(r => new OfferingSuggestionProviderDto { Id = r.ProviderId!.Value, DisplayName = r.ProviderName!, HasOfferings = r.ProviderHasOfferings })
                    .ToList()
            })
            .OrderByDescending(g => g.Count)
            .ThenBy(g => g.NormalizedText, StringComparer.Ordinal)
            .ToList();

        // One small query per group: the list is short (the admin clears it) and the query stays readable.
        foreach (var group in groups)
        {
            group.SimilarOfferings = await FindSimilarOfferingsAsync(group.NormalizedText);
        }

        return groups;
    }

    // POST /api/admin/offering-suggestions/assign
    public async Task AssignAsync(OfferingSuggestionAssignDto dto)
    {
        var normalizedText = OfferingSuggestionText.Normalize(dto.NormalizedText);
        var offeringId = dto.OfferingId!.Value;

        await using var transaction = await dbContext.Database.BeginTransactionAsync();

        var suggestions = await LoadPendingAsync(normalizedText);
        var offering = await dbContext.Offerings.FirstOrDefaultAsync(o => o.Id == offeringId)
                       ?? throw OfferingSuggestionErrors.OfferingNotFound(offeringId);

        var now = DateTime.UtcNow;

        // The offering goes to every ficha of the group (the ones that already have it are left alone).
        var providerIds = suggestions
            .Where(s => s.ProviderId != null)
            .Select(s => s.ProviderId!.Value)
            .Distinct()
            .ToList();
        var alreadyOffering = await dbContext.ProviderOfferings
            .Where(po => po.OfferingId == offeringId && providerIds.Contains(po.ProviderId))
            .Select(po => po.ProviderId)
            .ToListAsync();
        foreach (var providerId in providerIds.Except(alreadyOffering))
        {
            dbContext.ProviderOfferings.Add(new ProviderOffering
            {
                ProviderId = providerId,
                OfferingId = offeringId,
                CreatedAt = now
            });
        }

        if (dto.AddAsKeyword)
        {
            AddKeyword(offering, normalizedText);
        }

        foreach (var suggestion in suggestions)
        {
            suggestion.Status = OfferingSuggestionStatus.Assigned;
            suggestion.OfferingId = offeringId;
            suggestion.ResolvedAt = now;
        }

        await dbContext.SaveChangesAsync();

        await dbContext.Providers
            .Where(p => providerIds.Contains(p.Id))
            .ExecuteUpdateAsync(s => s.SetProperty(p => p.UpdatedAt, now));

        await transaction.CommitAsync();
        logger.LogInformation(
            "Suggestions assigned: Offering={OfferingId}, Rows={Count}, Fichas={ProviderCount}, Keyword={AddAsKeyword}",
            offeringId, suggestions.Count, providerIds.Count, dto.AddAsKeyword);
    }

    // POST /api/admin/offering-suggestions/dismiss
    public async Task DismissAsync(OfferingSuggestionDismissDto dto)
    {
        var suggestions = await LoadPendingAsync(OfferingSuggestionText.Normalize(dto.NormalizedText));

        var now = DateTime.UtcNow;
        foreach (var suggestion in suggestions)
        {
            suggestion.Status = OfferingSuggestionStatus.Dismissed;
            suggestion.ResolvedAt = now;
        }

        await dbContext.SaveChangesAsync();
        logger.LogInformation("Suggestions dismissed: Rows={Count}", suggestions.Count);
    }

    private async Task<List<OfferingSuggestion>> LoadPendingAsync(string normalizedText)
    {
        var suggestions = await dbContext.OfferingSuggestions
            .Where(s => s.NormalizedText == normalizedText && s.Status == OfferingSuggestionStatus.Pending)
            .ToListAsync();

        return suggestions.Count > 0 ? suggestions : throw OfferingSuggestionErrors.SuggestionNotFound(normalizedText);
    }

    // Same rules as when an admin types the keywords of an offering (trim, no duplicates ignoring case) and its limits.
    private static void AddKeyword(Offering offering, string keyword)
    {
        if (keyword.Length > MaxKeywordLength)
        {
            throw ValidationFailedException.ForField("addAsKeyword", "The text is too long to be a keyword.");
        }

        var keywords = OfferingService.NormalizeKeywords(offering.Keywords.Append(keyword));
        if (keywords.Count > MaxKeywords)
        {
            throw ValidationFailedException.ForField("addAsKeyword", "The service already has the maximum number of keywords.");
        }

        if (keywords.Count != offering.Keywords.Count)
        {
            offering.Keywords = keywords;
        }
    }

    // Offerings whose name or keywords contain the text, or look like it (pg_trgm), best match first.
    private async Task<List<SimilarOfferingDto>> FindSimilarOfferingsAsync(string normalizedText)
    {
        var pattern = LikePattern.Contains(normalizedText);

        return await dbContext.Offerings
            .Where(o => SearchText.Matches(o.Name, pattern)
                        || o.Keywords.Any(k => SearchText.Matches(k, pattern))
                        || EF.Functions.TrigramsSimilarity(AppDbContext.FUnaccent(o.Name.ToLower()), normalizedText) > SimilarityThreshold
                        || o.Keywords.Any(k =>
                            EF.Functions.TrigramsSimilarity(AppDbContext.FUnaccent(k.ToLower()), normalizedText) > SimilarityThreshold))
            .OrderByDescending(o => EF.Functions.TrigramsSimilarity(AppDbContext.FUnaccent(o.Name.ToLower()), normalizedText))
            .ThenBy(o => o.Name)
            .ThenBy(o => o.Id)
            .Take(SimilarOfferingsLimit)
            .Select(o => new SimilarOfferingDto { Id = o.Id, Name = o.Name, CategoryName = o.Category.Name })
            .ToListAsync();
    }
}
