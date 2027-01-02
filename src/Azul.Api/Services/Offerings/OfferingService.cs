using System.Linq.Expressions;
using Azul.Api.Common.Exceptions;
using Azul.Api.Common.Pagination;
using Azul.Api.Common.Search;
using Azul.Api.Data;
using Azul.Api.DTOs.Categories;
using Azul.Api.DTOs.Offerings;
using Azul.Api.Entities;
using Microsoft.EntityFrameworkCore;

namespace Azul.Api.Services.Offerings;

public class OfferingService(AppDbContext dbContext) : IOfferingService
{
    private static readonly Expression<Func<Offering, OfferingDto>> ToDto =
        o => new OfferingDto { Id = o.Id, Name = o.Name, CategoryId = o.CategoryId, Keywords = o.Keywords };

    private static readonly Expression<Func<Offering, OfferingSummaryDto>> ToSummaryDto =
        o => new OfferingSummaryDto { Id = o.Id, Name = o.Name };

    private static readonly Expression<Func<Offering, OfferingListItemDto>> ToListItemDto =
        o => new OfferingListItemDto
        {
            Id = o.Id,
            Name = o.Name,
            Keywords = o.Keywords,
            Category = new CategoryRefDto { Id = o.Category.Id, Name = o.Category.Name }
        };

    public async Task<OfferingSearchPageDto> SearchAsync(OfferingSearchQuery query)
    {
        if (query.CategoryId is not null)
        {
            var categoryExists = await dbContext.Categories.AnyAsync(c => c.Id == query.CategoryId.Value);
            if (!categoryExists)
            {
                throw new NotFoundException("category", query.CategoryId.Value);
            }
        }

        IQueryable<Offering> matching = dbContext.Offerings;
        var text = query.Text?.Trim();
        var hasText = !string.IsNullOrWhiteSpace(text);
        var singular = hasText ? LikePattern.Singular(text!) : "";
        if (hasText)
        {
            var pattern = LikePattern.Contains(singular);
            matching = matching.Where(o =>
                SearchText.Matches(o.Name, pattern)
                || o.Keywords.Any(keyword => SearchText.Matches(keyword, pattern)));
        }

        // Per category with the text only, so they stay the same whichever category is chosen.
        var categoryCounts = await matching
            .GroupBy(o => o.CategoryId)
            .Select(g => new OfferingCategoryCountDto { CategoryId = g.Key, Count = g.Count() })
            .OrderBy(c => c.CategoryId)
            .ToListAsync();

        var filtered = query.CategoryId is null
            ? matching
            : matching.Where(o => o.CategoryId == query.CategoryId.Value);

        IOrderedQueryable<Offering> ordered;
        if (hasText)
        {
            var startsWith = LikePattern.StartsWith(singular);
            var wordStart = LikePattern.WordStart(singular);
            // Three levels: the name starts with the text, a word of the name starts with it, or it is
            // only contained (or matched by a keyword). Each level keeps the alphabetical order.
            ordered = filtered
                .OrderBy(o => SearchText.Matches(o.Name, startsWith)
                    ? 0
                    : SearchText.Matches(o.Name, wordStart) ? 1 : 2)
                .ThenBy(o => o.Name)
                .ThenBy(o => o.Id);
        }
        else
        {
            ordered = filtered.OrderBy(o => o.Name).ThenBy(o => o.Id);
        }

        var page = await ordered.Select(ToListItemDto).PaginateAsync(query);
        var total = query.CategoryId is null
            ? categoryCounts.Sum(c => c.Count)
            : categoryCounts.FirstOrDefault(c => c.CategoryId == query.CategoryId.Value)?.Count ?? 0;

        return new OfferingSearchPageDto
        {
            Items = page.Items,
            Page = page.Page,
            PageSize = page.PageSize,
            HasMore = page.HasMore,
            Total = total,
            CategoryCounts = categoryCounts
        };
    }

    // The services suggested next to the results of GET /api/search, with the same word rules as the providers.
    public async Task<List<OfferingListItemDto>> SuggestAsync(SearchWords search, int limit)
    {
        return await dbContext.Offerings
            .WhereMatchesWords(search)
            .OrderBySearch(search)
            .Take(limit)
            .Select(ToListItemDto)
            .ToListAsync();
    }

    public async Task<OfferingDto> GetByIdAsync(int id)
    {
        return await dbContext.Offerings
                   .Where(o => o.Id == id)
                   .Select(ToDto)
                   .FirstOrDefaultAsync()
               ?? throw new NotFoundException("offering", id);
    }

    public async Task<List<OfferingSummaryDto>> GetByCategoryAsync(int categoryId)
    {
        var categoryExists = await dbContext.Categories.AnyAsync(c => c.Id == categoryId);
        if (!categoryExists)
        {
            throw new NotFoundException("category", categoryId);
        }

        return await dbContext.Offerings
            .Where(o => o.CategoryId == categoryId)
            .OrderBy(o => o.Name)
            .Select(ToSummaryDto)
            .ToListAsync();
    }

    // Servicios al azar (Home). Distintos en cada llamada; Postgres sortea con random().
    public async Task<List<OfferingSummaryDto>> GetRandomAsync(int count)
    {
        return await dbContext.Offerings
            .OrderBy(o => EF.Functions.Random())
            .Take(count)
            .Select(ToSummaryDto)
            .ToListAsync();
    }

    public async Task<OfferingDto> CreateAsync(OfferingSaveDto offeringSaveDto)
    {
        var categoryId = offeringSaveDto.CategoryId!.Value;
        if (!await dbContext.Categories.AnyAsync(c => c.Id == categoryId))
        {
            throw ValidationFailedException.ForField("categoryId", "La categoría no existe.");
        }

        var name = offeringSaveDto.Name.Trim();
        if (await NameExists(name, categoryId))
        {
            throw ConflictException.Duplicate("name");
        }

        var offering = new Offering
        {
            Name = name,
            CategoryId = categoryId,
            Keywords = NormalizeKeywords(offeringSaveDto.Keywords)
        };
        dbContext.Add(offering);
        await dbContext.SaveChangesAsync();

        return new OfferingDto
        {
            Id = offering.Id,
            Name = offering.Name,
            CategoryId = offering.CategoryId,
            Keywords = offering.Keywords
        };
    }

    public async Task UpdateAsync(int id, OfferingSaveDto offeringSaveDto)
    {
        var offering = await dbContext.Offerings.FindAsync(id)
                       ?? throw new NotFoundException("offering", id);

        var categoryId = offeringSaveDto.CategoryId!.Value;
        if (categoryId != offering.CategoryId
            && !await dbContext.Categories.AnyAsync(c => c.Id == categoryId))
        {
            throw ValidationFailedException.ForField("categoryId", "La categoría no existe.");
        }

        var name = offeringSaveDto.Name.Trim();
        if (await NameExists(name, categoryId, excludeId: id))
        {
            throw ConflictException.Duplicate("name");
        }

        offering.Name = name;
        offering.CategoryId = categoryId;
        if (offeringSaveDto.Keywords is not null)
        {
            offering.Keywords = NormalizeKeywords(offeringSaveDto.Keywords);
        }

        await dbContext.SaveChangesAsync();
    }

    public async Task DeleteAsync(int id)
    {
        if (await dbContext.ProviderOfferings.AnyAsync(po => po.OfferingId == id))
        {
            throw new ConflictException(
                "offering_has_providers", "No se puede borrar un servicio que ofrecen proveedores.");
        }

        var deletedRows = await dbContext.Offerings
            .Where(o => o.Id == id)
            .ExecuteDeleteAsync();

        if (deletedRows == 0)
        {
            throw new NotFoundException("offering", id);
        }
    }

    // Trims, drops empty entries and removes case-insensitive duplicates (keeps the first spelling).
    public static List<string> NormalizeKeywords(IEnumerable<string>? keywords)
    {
        return (keywords ?? [])
            .Where(keyword => !string.IsNullOrWhiteSpace(keyword))
            .Select(keyword => keyword.Trim())
            .DistinctBy(keyword => keyword.ToLowerInvariant())
            .ToList();
    }

    private Task<bool> NameExists(string name, int categoryId, int? excludeId = null)
    {
        return dbContext.Offerings
            .AnyAsync(o => o.Id != excludeId
                           && o.CategoryId == categoryId
                           && o.Name.ToLower() == name.ToLower());
    }
}
