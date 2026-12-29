using Azul.Api.Common.Search;
using Azul.Api.DTOs.Providers;
using Azul.Api.Entities;

namespace Azul.Api.Services.Providers;

public static class ProviderSorting
{
    // Most complete profile first (ProviderProfile.Score); then the newest.
    public static IOrderedQueryable<Provider> SortByProfileCompleteness(this IQueryable<Provider> providers)
    {
        return providers
            .OrderByDescending(ProviderProfile.Score)
            .ThenByDescending(p => p.FirstPublishedAt)
            .ThenBy(p => p.Id);
    }

    // Order of a public search: with words and the default order (Relevance), the most relevant first;
    // an order the person picked (Newest) is kept as it is.
    public static IOrderedQueryable<Provider> OrderBySearch(
        this IQueryable<Provider> providers, ProviderSort providerSort, SearchWords search)
    {
        return providerSort == ProviderSort.Relevance && search.Words.Count > 0
            ? providers.SortByRelevance(search)
            : providers.OrderBySort(providerSort);
    }

    // First the providers that wrote the words themselves (name or description), then the ones whose offering
    // names match, then the ones found only by offering keywords. Ties go by the most complete profile.
    private static IOrderedQueryable<Provider> SortByRelevance(this IQueryable<Provider> providers, SearchWords search)
    {
        var words = search.TextWords.ToArray();
        return providers
            .OrderByDescending(p => words.Count(word =>
                SearchText.MatchesWord(p.DisplayName, word) || SearchText.MatchesWord(p.Description, word)))
            .ThenByDescending(p => words.Count(word =>
                p.Offerings.Any(po => SearchText.MatchesWord(po.Offering.Name, word))))
            .ThenByDescending(ProviderProfile.Score)
            .ThenByDescending(p => p.FirstPublishedAt)
            .ThenBy(p => p.Id);
    }

    // Siempre devuelve un orden total (desempata por Id) para que las páginas no se repitan ni se salteen.
    public static IOrderedQueryable<Provider> OrderBySort(this IQueryable<Provider> providers, ProviderSort providerSort)
    {
        switch (providerSort)
        {
            case ProviderSort.Newest:
                return providers.OrderByDescending(p => p.FirstPublishedAt).ThenBy(p => p.Id);

            case ProviderSort.Relevance:
                return providers.SortByProfileCompleteness();

            default:
                throw new ArgumentOutOfRangeException(nameof(providerSort), providerSort, null);
        }
    }
}
