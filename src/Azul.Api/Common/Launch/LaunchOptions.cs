namespace Azul.Api.Common.Launch;

// "Launch" section. In Cloud Run: Launch__IsPrelaunch, Launch__CategoriesToOpen, Launch__ProvidersPerCategory.
public class LaunchOptions
{
    // While true, the public catalog (search, provider lists, public fichas) answers 404 not_available_yet.
    // Signing up, signing in, "Mi ficha", the catalog of categories and services and the admin panel keep working.
    public bool IsPrelaunch { get; set; }

    // Opening rule shown on the prelaunch page: the guide opens when this many categories are ready...
    public int CategoriesToOpen { get; set; } = 5;

    // ...and a category is ready when it has this many published fichas.
    public int ProvidersPerCategory { get; set; } = 8;

    // How many of the last published fichas GET /api/prelaunch returns ("Recién sumados").
    public int LatestCount { get; set; } = 8;

    // Categories left out of the prelaunch counters, by name (e.g. "Otros servicios", the catch-all nobody browses).
    // Set in appsettings.json; Launch__ExcludedCategories__0 in Cloud Run would replace it.
    public List<string> ExcludedCategories { get; set; } = [];
}
