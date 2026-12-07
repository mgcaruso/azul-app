namespace Azul.Api.DTOs.Prelaunch;

// A recently published ficha for the prelaunch page: profile only, no contact data.
public class PrelaunchProviderDto
{
    public int Id { get; set; }

    public required string DisplayName { get; set; }

    // The category with most of its services (same rule as the public ficha).
    public string? CategoryName { get; set; }

    public string? PhotoUrl { get; set; }

    public DateTime? PublishedAt { get; set; }
}
