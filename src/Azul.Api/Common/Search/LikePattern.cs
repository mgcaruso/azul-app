namespace Azul.Api.Common.Search;

public static class LikePattern
{
    // Patrón para LIKE "contiene", en minúsculas y con %, _ y \ escapados.
    // Se usa junto con f_unaccent(lower(columna)) para buscar sin tildes ni mayúsculas.
    public static string Contains(string text)
        => $"%{Escape(text)}%".ToLowerInvariant();

    // Pattern for a "starts with" LIKE, built the same way as Contains.
    public static string StartsWith(string text)
        => $"{Escape(text)}%".ToLowerInvariant();

    // Pattern for a LIKE that matches when any word of the value starts with the text.
    public static string WordStart(string text)
        => $"% {Escape(text)}%".ToLowerInvariant();

    // Drops a trailing plural "s" so "notebooks" also finds "notebook" (and the other way round,
    // since the filter is a "contains"). Short words are left alone.
    public static string Singular(string text)
        => text.Length > 3 && text.EndsWith('s') ? text[..^1] : text;

    private static string Escape(string value)
        => value.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_");
}
