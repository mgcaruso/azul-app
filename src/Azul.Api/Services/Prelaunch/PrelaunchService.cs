using Azul.Api.Common.Launch;
using Azul.Api.Data;
using Azul.Api.DTOs.Prelaunch;
using Azul.Api.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Azul.Api.Services.Prelaunch;

public class PrelaunchService(AppDbContext dbContext, IOptions<LaunchOptions> options) : IPrelaunchService
{
    // Every category is returned, also the ones nobody shows (the front decides that, e.g. "Otros servicios").
    public async Task<PrelaunchDto> GetAsync()
    {
        var rules = options.Value;

        var published = await dbContext.Providers.CountAsync(p => p.Status == ProviderStatus.Published);

        var categories = await dbContext.Categories
            .OrderBy(c => c.Name)
            .Select(c => new
            {
                c.Id,
                c.Name,
                Published = dbContext.ProviderOfferings
                    .Where(po => po.Offering.CategoryId == c.Id && po.Provider.Status == ProviderStatus.Published)
                    .Select(po => po.ProviderId)
                    .Distinct()
                    .Count()
            })
            .ToListAsync();

        return new PrelaunchDto
        {
            Published = published,
            CategoriesToOpen = rules.CategoriesToOpen,
            ProvidersPerCategory = rules.ProvidersPerCategory,
            ReadyCategories = categories.Count(c => c.Published >= rules.ProvidersPerCategory),
            Categories = categories
                .Select(c => new PrelaunchCategoryDto
                {
                    Id = c.Id,
                    Name = c.Name,
                    Published = c.Published,
                    Percent = Math.Min(100, c.Published * 100 / rules.ProvidersPerCategory)
                })
                .ToList()
        };
    }
}
