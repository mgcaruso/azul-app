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

    // Progress towards opening, from 0 to 100: published fichas of the candidate categories, each one counted
    // up to ProvidersPerCategory, compared with CategoriesToOpen * ProvidersPerCategory.
    public int Percent { get; set; }

    // Fichas still missing in the candidate categories to open (0 when every candidate is ready).
    public int MissingProviders { get; set; }

    // The last published fichas (up to Launch:LatestCount), newest first. Profile only, no contact.
    public List<PrelaunchProviderDto> Latest { get; set; } = [];

    // Categories, the one with the most published fichas first.

    public List<PrelaunchCategoryDto> Categories { get; set; } = [];
}
