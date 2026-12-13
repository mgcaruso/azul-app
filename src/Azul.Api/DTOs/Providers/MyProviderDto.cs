using Azul.Api.Entities;

namespace Azul.Api.DTOs.Providers;

// La ficha vista por su dueña: lo público más el estado de la revisión.
public class MyProviderDto : ProviderDto
{
    // Only set for Individual: the edit form uses them instead of splitting DisplayName. Null for the other types.
    public string? FirstName { get; set; }
    public string? LastName { get; set; }
    public ProviderStatus Status { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? FirstPublishedAt { get; set; }

    // The services the owner suggested: every pending one plus the ones resolved in the last days, so the owner
    // sees what happened to each (assigned to a catalog service or dismissed).
    public List<MySuggestionDto> Suggestions { get; set; } = [];
}
