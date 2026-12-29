namespace Azul.Api.DTOs.Providers;

public enum ProviderSort
{
    // With text, the best match first; ties (and searches without text) go by the most complete profile.
    Relevance = 1,
    Newest = 2,

    // Old name of Relevance. Still accepted so the front in production keeps working until the new one is
    // deployed; remove it after that deploy.
    Featured = Relevance
}
