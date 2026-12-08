using Azul.Api.DTOs.Sitemap;

namespace Azul.Api.Services.Sitemap;

public interface ISitemapService
{
    Task<SitemapDto> GetAsync();
}
