namespace Azul.Api.DTOs.Sitemap;

// What the front's Worker needs to build /sitemap.xml: only public pages, only ids and dates.
public class SitemapDto
{
    public List<SitemapProviderDto> Providers { get; set; } = [];

    // Categories and services with at least one published ficha (an empty page is not worth indexing).
    public List<int> CategoryIds { get; set; } = [];
    public List<int> OfferingIds { get; set; } = [];
}

public class SitemapProviderDto
{
    public required string PublicCode { get; set; }
    public DateTime UpdatedAt { get; set; }
}
