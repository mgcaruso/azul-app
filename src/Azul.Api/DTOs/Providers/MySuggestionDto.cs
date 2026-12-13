using Azul.Api.Entities;

namespace Azul.Api.DTOs.Providers;

// One service the owner suggested, with what happened to it.
public class MySuggestionDto
{
    // What the owner typed.
    public required string Text { get; set; }

    public OfferingSuggestionStatus Status { get; set; }

    // The catalog service it was assigned to. Only set when Status is Assigned.
    public string? OfferingName { get; set; }
}
