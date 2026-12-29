using Azul.Api.Common.Search;

namespace Azul.Api.Tests.Search;

public class SearchWordsTests
{
    [Theory]
    [InlineData("arreglo de lavarropas", new[] { "arreglo", "lavarropa" })]
    [InlineData("Uñas", new[] { "uña" })]
    [InlineData("MECÁNICO  Lunes", new[] { "mecanico" })]
    [InlineData("servicio de mecánica", new[] { "mecanica" })]
    [InlineData("electricistas", new[] { "electricista" })]
    [InlineData("gas", new[] { "gas" })]
    [InlineData("by.emm.nails", new[] { "by", "emm", "nail" })]
    [InlineData("uñas, uña", new[] { "uña" })]
    [InlineData("lunes a viernes 20 hs", new[] { "20" })]
    public void Parse_keeps_the_words_to_search(string text, string[] expected)
    {
        Assert.Equal(expected, SearchWords.Parse(text).Words);
    }

    [Theory]
    [InlineData("servicios")]
    [InlineData("de la")]
    public void Parse_of_only_stop_words_matches_nothing(string text)
    {
        var search = SearchWords.Parse(text);

        Assert.True(search.MatchesNothing);
        Assert.Empty(search.Words);
    }

    [Theory]
    [InlineData("   ")]
    [InlineData(null)]
    public void Parse_without_text_has_no_text(string? text)
    {
        var search = SearchWords.Parse(text);

        Assert.False(search.HasText);
        Assert.False(search.MatchesNothing);
    }

    [Fact]
    public void Parse_keeps_numbers_apart()
    {
        var search = SearchWords.Parse("Box 52 1er");

        Assert.Equal(["box", "1er"], search.TextWords);
        Assert.Equal(["52"], search.NumberWords);
        Assert.Equal(["box", "52", "1er"], search.Words);
    }

    [Fact]
    public void Parse_caps_the_number_of_words()
    {
        Assert.Equal(6, SearchWords.Parse("uno dos tres cuatro cinco seis siete ocho").Words.Count);
    }
}
