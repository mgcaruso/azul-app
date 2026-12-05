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

    // Raw text of the services suggested and not resolved yet (shown as "under review").
    public List<string> PendingSuggestions { get; set; } = [];

    // Raw text of the suggestions an admin dismissed, only while the ficha has no service at all (it needs the owner's attention).
    public List<string> DismissedSuggestions { get; set; } = [];
}
