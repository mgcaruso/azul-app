namespace Azul.Api.DTOs.Suggestions;

// Pending suggestions that share the same normalized text.
public class ServiceSuggestionGroupDto
{
    public required string NormalizedText { get; set; }

    // The spelling most people used.
    public required string Text { get; set; }

    public int Count { get; set; }
    public List<ServiceSuggestionProviderDto> Providers { get; set; } = [];
    public List<SimilarOfferingDto> SimilarOfferings { get; set; } = [];
}

public class ServiceSuggestionProviderDto
{
    public int Id { get; set; }
    public required string DisplayName { get; set; }

    // False when the ficha has no service: dismissing the suggestion leaves it with nothing to publish.
    public bool HasOfferings { get; set; }
}

public class SimilarOfferingDto
{
    public int Id { get; set; }
    public required string Name { get; set; }
    public required string CategoryName { get; set; }
}
