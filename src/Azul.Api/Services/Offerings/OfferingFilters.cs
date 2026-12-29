using Azul.Api.Common.Search;
using Azul.Api.Entities;

namespace Azul.Api.Services.Offerings;

// Word search over offerings (see SearchWords): the same rules as the provider search, for the services
// suggested next to its results.
public static class OfferingFilters
{
    // Every word has to start a word in the name or in one of the keywords; a number only counts in the name.
    public static IQueryable<Offering> WhereMatchesWords(this IQueryable<Offering> offerings, SearchWords search)
    {
        if (!search.HasText)
        {
            return offerings;
        }

        if (search.MatchesNothing)
        {
            return offerings.Where(_ => false);
        }

        foreach (var number in search.NumberWords)
        {
            offerings = offerings.Where(o => SearchText.MatchesWord(o.Name, number));
        }

        foreach (var word in search.TextWords)
        {
            offerings = offerings.Where(o =>
                SearchText.MatchesWord(o.Name, word)
                || o.Keywords.Any(keyword => SearchText.MatchesWord(keyword, word)));
        }

        return offerings;
    }

    // The offerings whose name holds more of the words first; ties in alphabetical order.
    public static IOrderedQueryable<Offering> OrderBySearch(this IQueryable<Offering> offerings, SearchWords search)
    {
        var words = search.Words.ToArray();
        return offerings
            .OrderByDescending(o => words.Count(word => SearchText.MatchesWord(o.Name, word)))
            .ThenBy(o => o.Name)
            .ThenBy(o => o.Id);
    }
}
