namespace Azul.Api.DTOs.Prelaunch;

// GET /api/prelaunch: real numbers and the opening rule. The front decides what to show.
public class PrelaunchDto
{
    // Published fichas, each one once even if it has services in several categories.
    public int Published { get; set; }

    public int CategoriesToOpen { get; set; }

    public int ProvidersPerCategory { get; set; }

    // Categories that already have ProvidersPerCategory published fichas.
    public int ReadyCategories { get; set; }

    public List<PrelaunchCategoryDto> Categories { get; set; } = [];
}
