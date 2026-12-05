using System.ComponentModel.DataAnnotations;

namespace Azul.Api.Entities;

// A service somebody asked for that is not in the catalog yet: either a loose suggestion (search with no results)
// or one that came with a ficha. It is only a notice for the admin, who assigns an existing offering or dismisses it.
public class OfferingSuggestion
{
    public int Id { get; set; }

    // What the person typed (trimmed, whitespace collapsed).
    [MaxLength(80)]
    public required string Text { get; set; }

    // Lowercase, no diacritics, whitespace collapsed. Suggestions with the same value are grouped for the admin.
    [MaxLength(80)]
    public required string NormalizedText { get; set; }

    // NULL for a loose suggestion, or if the ficha was deleted.
    public int? ProviderId { get; set; }
    public Provider? Provider { get; set; }

    // NULL if the person was not signed in, or if the account was deleted.
    public Guid? UserId { get; set; }

    public OfferingSuggestionStatus Status { get; set; } = OfferingSuggestionStatus.Pending;

    // The offering it was assigned to. Only set when Status is Assigned.
    public int? OfferingId { get; set; }
    public Offering? Offering { get; set; }

    public DateTime CreatedAt { get; set; }
    public DateTime? ResolvedAt { get; set; }
}
