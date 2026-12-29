using System.Globalization;
using System.Text;

namespace Azul.Api.Common.Search;

// The words of a search, parsed once and shared by the filter and the order: lowercase, without accents
// (ñ is kept), without stop words and without a trailing plural "s". Each word is matched with
// SearchText.MatchesWord. Words made only of digits are kept apart (NumberWords): in free text they are
// usually phones, addresses, hours or prices, so a search compares them only with names.
// Nothing here knows about providers, so other searches can reuse it.
public sealed class SearchWords
{
    // A search with more words than this ignores the rest, so one request cannot run an endless query.
    private const int MaxWords = 6;

    // Words people type that say nothing about what they look for. Only words seen adding noise go here;
    // grow it from real searches in the logs, not by guessing. Written without accents.
    private static readonly HashSet<string> StopWords =
    [
        "a", "al", "con", "de", "del", "el", "en", "la", "las", "lo", "los", "o", "para", "por", "que", "un", "una", "unos", "y",
        "servicio", "servicios", "trabajo", "trabajos", "trabajamos",
        "lunes", "martes", "miercoles", "jueves", "viernes", "sabado", "sabados", "domingo", "domingos", "hs"
    ];

    // Placeholder that keeps ñ through the accent removal.
    private const char EnieMark = '\u0001';

    private SearchWords(bool hasText, string[] words)
    {
        HasText = hasText;
        Words = words;
        TextWords = words.Where(word => !IsNumber(word)).ToArray();
        NumberWords = words.Where(IsNumber).ToArray();
    }

    // The person typed something (maybe only stop words).
    public bool HasText { get; }

    // Every word, in the order typed.
    public IReadOnlyList<string> Words { get; }

    // The words with some letter: compared with names, descriptions and keywords.
    public IReadOnlyList<string> TextWords { get; }

    // The words made only of digits ("52"): compared only with names.
    public IReadOnlyList<string> NumberWords { get; }

    // There was text but every word was a stop word ("servicios"): such a search finds nothing.
    public bool MatchesNothing => HasText && Words.Count == 0;

    public static SearchWords Parse(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return new SearchWords(false, []);
        }

        var words = new List<string>();
        foreach (var rawWord in SplitWords(Normalize(text)))
        {
            if (StopWords.Contains(rawWord))
            {
                continue;
            }

            var word = LikePattern.Singular(rawWord);
            if (!words.Contains(word))
            {
                words.Add(word);
            }

            if (words.Count == MaxWords)
            {
                break;
            }
        }

        return new SearchWords(true, words.ToArray());
    }

    private static bool IsNumber(string word) => word.All(char.IsDigit);

    // Lowercase and without accents, except ñ, the same way f_matches_word reads the columns.
    private static string Normalize(string text)
    {
        var decomposed = text.ToLowerInvariant().Replace('ñ', EnieMark).Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder(decomposed.Length);
        foreach (var character in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(character) != UnicodeCategory.NonSpacingMark)
            {
                builder.Append(character);
            }
        }

        return builder.ToString().Normalize(NormalizationForm.FormC).Replace(EnieMark, 'ñ');
    }

    // Words are runs of letters and digits; anything else separates them. Because of this a word never
    // carries a regex character into f_matches_word.
    private static IEnumerable<string> SplitWords(string text)
    {
        var current = new StringBuilder();
        foreach (var character in text)
        {
            if (char.IsLetterOrDigit(character))
            {
                current.Append(character);
            }
            else if (current.Length > 0)
            {
                yield return current.ToString();
                current.Clear();
            }
        }

        if (current.Length > 0)
        {
            yield return current.ToString();
        }
    }
}
