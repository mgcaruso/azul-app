using Azul.Api.Common.Launch;
using Azul.Api.Data;
using Azul.Api.DTOs.Prelaunch;
using Azul.Api.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Azul.Api.Services.Prelaunch;

public class PrelaunchService(AppDbContext dbContext, IOptions<LaunchOptions> options) : IPrelaunchService
{
    // No category is fixed in advance: the candidates are the CategoriesToOpen categories with the most
    // published fichas right now. Categories in ExcludedCategories (e.g. "Otros servicios") are left out.
    public async Task<PrelaunchDto> GetAsync()
    {
        var rules = options.Value;
        var excluded = rules.ExcludedCategories;

        var published = await dbContext.Providers.CountAsync(p => p.Status == ProviderStatus.Published);

        var categories = await dbContext.Categories
            .Where(c => !excluded.Contains(c.Name))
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

        // Biggest first; a tie goes by name so the answer is always the same.
        var ordered = categories
            .OrderByDescending(c => c.Published)
            .ThenBy(c => c.Name)
            .ToList();
        var candidateIds = ordered.Take(rules.CategoriesToOpen).Select(c => c.Id).ToHashSet();

        // Each candidate counts up to the goal: a category with 12 does not make up for one with 2.
        var goal = rules.CategoriesToOpen * rules.ProvidersPerCategory;
        var reached = ordered
            .Where(c => candidateIds.Contains(c.Id))
            .Sum(c => Math.Min(c.Published, rules.ProvidersPerCategory));

        return new PrelaunchDto
        {
            Published = published,
            CategoriesToOpen = rules.CategoriesToOpen,
            ProvidersPerCategory = rules.ProvidersPerCategory,
            ReadyCategories = categories.Count(c => c.Published >= rules.ProvidersPerCategory),
            Percent = reached * 100 / goal,
            MissingProviders = goal - reached,
            Categories = ordered
                .Select(c => new PrelaunchCategoryDto
                {
                    Id = c.Id,
                    Name = c.Name,
                    Published = c.Published,
                    Percent = Math.Min(100, c.Published * 100 / rules.ProvidersPerCategory),
                    IsCandidate = candidateIds.Contains(c.Id)
                })
                .ToList()
        };
    }
}
