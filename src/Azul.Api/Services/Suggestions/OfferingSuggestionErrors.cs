using Azul.Api.Common.Exceptions;

namespace Azul.Api.Services.Suggestions;

// Errors of the offering suggestions feature (and the rules that depend on it). The code is what the front reads.
public static class OfferingSuggestionErrors
{
    public const string UnresolvedSuggestionsCode = "unresolved_suggestions";
    public const string NoOfferingsCode = "no_offerings";
    public const string DuplicateSuggestionCode = "duplicate_suggestion";

    public static NotFoundException SuggestionNotFound(string normalizedText)
        => new("suggestion_not_found", "suggestion", normalizedText);

    public static NotFoundException OfferingNotFound(int offeringId)
        => new("offering_not_found", "offering", offeringId);

    public static ConflictException UnresolvedSuggestions()
        => new(UnresolvedSuggestionsCode, "The ficha has pending offering suggestions.");

    public static ConflictException NoOfferings()
        => new(NoOfferingsCode, "The ficha has no services.");

    public static ConflictException DuplicateSuggestion()
        => new(DuplicateSuggestionCode, "The ficha already has that suggestion.", "suggestedServices");
}
