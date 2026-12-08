using Azul.Api.Data;
using Azul.Api.DTOs.Sitemap;
using Azul.Api.Entities;
using Microsoft.EntityFrameworkCore;

namespace Azul.Api.Services.Sitemap;

public class SitemapService(AppDbContext dbContext) : ISitemapService
{
    public async Task<SitemapDto> GetAsync()
    {
        var providers = await dbContext.Providers
            .Where(p => p.Status == ProviderStatus.Published)
            .OrderBy(p => p.Id)
            .Select(p => new SitemapProviderDto { PublicCode = p.PublicCode, UpdatedAt = p.UpdatedAt })
            .ToListAsync();

        var published = dbContext.ProviderOfferings
            .Where(po => po.Provider.Status == ProviderStatus.Published);

        var offeringIds = await published
            .Select(po => po.OfferingId)
            .Distinct()
            .OrderBy(id => id)
            .ToListAsync();

        var categoryIds = await published
            .Select(po => po.Offering.CategoryId)
            .Distinct()
            .OrderBy(id => id)
            .ToListAsync();

        return new SitemapDto { Providers = providers, CategoryIds = categoryIds, OfferingIds = offeringIds };
    }
}
