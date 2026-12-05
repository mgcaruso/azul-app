namespace Azul.Api.DTOs.Suggestions;

public class OfferingSuggestionAssignDto
{
    public string NormalizedText { get; set; } = string.Empty;
    public int? OfferingId { get; set; }

    // Also add the text as a keyword of the offering (normalized with the usual keyword rules).
    public bool AddAsKeyword { get; set; }
}
