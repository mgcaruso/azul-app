using System.Linq.Expressions;
using Azul.Api.DTOs.Offerings;
using Azul.Api.DTOs.Providers;
using Azul.Api.Entities;

namespace Azul.Api.Services.Providers;

// Cómo se convierte un Provider en cada DTO, para usar dentro de un Select de EF.
// Son métodos que devuelven una Expression (y no métodos que reciben un Provider) para que EF
// pueda leer la fórmula y traducirla a SQL. photoBaseUrl llega como parámetro porque sale de la
// configuración; EF lo manda como un valor más de la consulta.
public static class ProviderProjections
{
    public static Expression<Func<Provider, ProviderSummaryDto>> ToSummaryDto(string photoBaseUrl) =>
        p => new ProviderSummaryDto
        {
            Id = p.Id,
            PublicCode = p.PublicCode,
            DisplayName = p.DisplayName,
            Type = p.Type,
            PhotoUrl = p.PhotoKey == null ? null : photoBaseUrl + p.PhotoKey,
            Description = p.Description,
            InstagramUsername = p.Contact.InstagramUsername,
            CategoryName = p.Offerings
                .OrderBy(po => po.Offering.Name)
                .Select(po => po.Offering.Category.Name)
                .FirstOrDefault(),
            TopOfferings = p.Offerings
                .OrderBy(po => po.Offering.Name)
                .Take(2)
                .Select(po => new OfferingSummaryDto { Id = po.Offering.Id, Name = po.Offering.Name })
                .ToList(),
            OfferingCount = p.Offerings.Count
        };

    public static Expression<Func<Provider, ProviderDto>> ToDto(string photoBaseUrl) =>
        p => new ProviderDto
        {
            Id = p.Id,
            PublicCode = p.PublicCode,
            DisplayName = p.DisplayName,
            Type = p.Type,
            Description = p.Description,
            PhotoUrl = p.PhotoKey == null ? null : photoBaseUrl + p.PhotoKey,
            PhoneNumber = p.Contact.PhoneNumber,
            CallPhone = p.Contact.CallPhone,
            ExtraUrl = p.Contact.ExtraUrl,
            InstagramUsername = p.Contact.InstagramUsername,
            Address = p.Address,
            Hours = p.Hours,
            // One correlated subquery (same SQL round trip): the category with most of this provider's offerings.
            MainCategory = p.Offerings
                .Select(po => po.Offering.Category)
                .OrderByDescending(c => p.Offerings.Count(x => x.Offering.CategoryId == c.Id))
                .ThenBy(c => c.Name)
                .Select(c => new MainCategoryDto { Id = c.Id, Name = c.Name })
                .FirstOrDefault(),
            Offerings = p.Offerings
                .OrderBy(po => po.Offering.Name)
                .Select(po => new OfferingSummaryDto { Id = po.Offering.Id, Name = po.Offering.Name })
                .ToList()
        };

    // How long a resolved suggestion keeps showing in the owner's "Mi ficha".
    public const int ResolvedSuggestionsDays = 30;

    // resolvedSince: resolved suggestions older than this are left out (pending ones always come).
    public static Expression<Func<Provider, MyProviderDto>> ToMyDto(string photoBaseUrl, DateTime resolvedSince) =>
        p => new MyProviderDto
        {
            Id = p.Id,
            PublicCode = p.PublicCode,
            DisplayName = p.DisplayName,
            FirstName = p.FirstName,
            LastName = p.LastName,
            Type = p.Type,
            Description = p.Description,
            PhotoUrl = p.PhotoKey == null ? null : photoBaseUrl + p.PhotoKey,
            PhoneNumber = p.Contact.PhoneNumber,
            CallPhone = p.Contact.CallPhone,
            ExtraUrl = p.Contact.ExtraUrl,
            InstagramUsername = p.Contact.InstagramUsername,
            Address = p.Address,
            Hours = p.Hours,
            // Same formula as in ToDto, so the owner sees the same cover color as the public profile.
            MainCategory = p.Offerings
                .Select(po => po.Offering.Category)
                .OrderByDescending(c => p.Offerings.Count(x => x.Offering.CategoryId == c.Id))
                .ThenBy(c => c.Name)
                .Select(c => new MainCategoryDto { Id = c.Id, Name = c.Name })
                .FirstOrDefault(),
            Offerings = p.Offerings
                .OrderBy(po => po.Offering.Name)
                .Select(po => new OfferingSummaryDto { Id = po.Offering.Id, Name = po.Offering.Name })
                .ToList(),
            Status = p.Status,
            CreatedAt = p.CreatedAt,
            FirstPublishedAt = p.FirstPublishedAt,
            Suggestions = p.OfferingSuggestions
                // A resolved one is hidden while the owner has suggested the same text again (it would show twice).
                .Where(s => s.Status == OfferingSuggestionStatus.Pending
                            || (s.ResolvedAt >= resolvedSince
                                && !p.OfferingSuggestions.Any(o =>
                                    o.Status == OfferingSuggestionStatus.Pending && o.NormalizedText == s.NormalizedText)))
                .OrderBy(s => s.CreatedAt)
                .ThenBy(s => s.Id)
                .Select(s => new MySuggestionDto
                {
                    Text = s.Text,
                    Status = s.Status,
                    OfferingName = s.Offering == null ? null : s.Offering.Name
                })
                .ToList()
        };

    public static Expression<Func<Provider, AdminProviderDto>> ToAdminDto(string photoBaseUrl) =>
        p => new AdminProviderDto
        {
            Id = p.Id,
            PublicCode = p.PublicCode,
            DisplayName = p.DisplayName,
            Type = p.Type,
            Description = p.Description,
            PhotoUrl = p.PhotoKey == null ? null : photoBaseUrl + p.PhotoKey,
            PhoneNumber = p.Contact.PhoneNumber,
            CallPhone = p.Contact.CallPhone,
            ExtraUrl = p.Contact.ExtraUrl,
            InstagramUsername = p.Contact.InstagramUsername,
            Address = p.Address,
            Hours = p.Hours,
            Offerings = p.Offerings
                .OrderBy(po => po.Offering.Name)
                .Select(po => new OfferingSummaryDto { Id = po.Offering.Id, Name = po.Offering.Name })
                .ToList(),
            FirstName = p.FirstName,
            LastName = p.LastName,
            PhotoKey = p.PhotoKey,
            Status = p.Status,
            HasUnreviewedChanges = p.HasUnreviewedChanges,
            CreatedAt = p.CreatedAt,
            FirstPublishedAt = p.FirstPublishedAt,
            PendingSuggestions = p.OfferingSuggestions
                .Where(s => s.Status == OfferingSuggestionStatus.Pending)
                .OrderBy(s => s.Id)
                .Select(s => s.Text)
                .ToList()
        };

    public static Expression<Func<Provider, AdminProviderListItemDto>> ToAdminListItemDto() =>
        p => new AdminProviderListItemDto
        {
            Id = p.Id,
            DisplayName = p.DisplayName,
            Type = p.Type,
            PhoneNumber = p.Contact.PhoneNumber,
            CallPhone = p.Contact.CallPhone,
            Status = p.Status,
            HasUnreviewedChanges = p.HasUnreviewedChanges,
            CreatedAt = p.CreatedAt
        };
}
