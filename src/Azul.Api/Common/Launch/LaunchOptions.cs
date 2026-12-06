namespace Azul.Api.Common.Launch;

// "Launch" section. In Cloud Run: Launch__IsPrelaunch=true.
public class LaunchOptions
{
    // While true, the public catalog (search, provider lists, public fichas) answers 404 not_available_yet.
    // Signing up, signing in, "Mi ficha", the catalog of categories and services and the admin panel keep working.
    public bool IsPrelaunch { get; set; }
}
