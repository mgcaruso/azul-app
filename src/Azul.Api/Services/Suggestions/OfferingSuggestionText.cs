using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Azul.Api.Services.Suggestions;

// How suggestion texts are cleaned and compared.
public static partial class OfferingSuggestionText
{
    public const int MinLength = 3;
    public const int MaxLength = 80;

    [GeneratedRegex(@"\s+")] private static partial Regex Whitespace();

    // Trim and collapse runs of whitespace into a single space. Never null.
    public static string Clean(string? text)
        => Whitespace().Replace(text ?? string.Empty, " ").Trim();

    public static bool IsValidLength(string? text)
    {
        var length = Clean(text).Length;
        return length is >= MinLength and <= MaxLength;
    }

    // Lowercase, no diacritics, whitespace collapsed: the key used to group the same suggestion written differently.
    public static string Normalize(string? text)
    {
        var decomposed = Clean(text).ToLowerInvariant().Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder(decomposed.Length);
        foreach (var c in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
            {
                builder.Append(c);
            }
        }

        return builder.ToString().Normalize(NormalizationForm.FormC);
    }
}
