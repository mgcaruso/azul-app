using System.Net.Http.Json;
using System.Text.Json;
using Azul.Api.Data;
using Azul.Api.Entities;
using Azul.Api.Tests.Auth;
using Microsoft.Extensions.DependencyInjection;

namespace Azul.Api.Tests.Sitemap;

// GET /api/sitemap lists only what is public: published fichas and the pages that have one.
[Collection(ApiCollection.Name)]
public class SitemapTests(AuthApiFactory factory)
{
    [Fact]
    public async Task Lists_published_fichas_and_their_offering_and_category_but_not_pending_ones()
    {
        var (offering, published, pending) = await AddDataAsync();

        var json = await factory.CreateClient().GetFromJsonAsync<JsonElement>("/api/sitemap");

        var codes = json.GetProperty("providers").EnumerateArray()
            .Select(p => p.GetProperty("publicCode").GetString())
            .ToList();
        Assert.Contains(published.PublicCode, codes);
        Assert.DoesNotContain(pending.PublicCode, codes);

        var offeringIds = json.GetProperty("offeringIds").EnumerateArray().Select(e => e.GetInt32()).ToList();
        Assert.Contains(offering.Id, offeringIds);

        var categoryIds = json.GetProperty("categoryIds").EnumerateArray().Select(e => e.GetInt32()).ToList();
        Assert.Contains(offering.CategoryId, categoryIds);
    }

    [Fact]
    public async Task Offering_with_only_pending_fichas_is_left_out()
    {
        using var scope = factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var offering = await NewOfferingAsync(dbContext);
        dbContext.Providers.Add(NewProvider(ProviderStatus.Pending, offering));
        await dbContext.SaveChangesAsync();

        var json = await factory.CreateClient().GetFromJsonAsync<JsonElement>("/api/sitemap");

        var offeringIds = json.GetProperty("offeringIds").EnumerateArray().Select(e => e.GetInt32()).ToList();
        Assert.DoesNotContain(offering.Id, offeringIds);
    }

    private async Task<(Offering Offering, Provider Published, Provider Pending)> AddDataAsync()
    {
        using var scope = factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var offering = await NewOfferingAsync(dbContext);
        var published = NewProvider(ProviderStatus.Published, offering);
        var pending = NewProvider(ProviderStatus.Pending, offering);
        dbContext.Providers.AddRange(published, pending);
        await dbContext.SaveChangesAsync();
        return (offering, published, pending);
    }

    private static async Task<Offering> NewOfferingAsync(AppDbContext dbContext)
    {
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var category = new Category { Name = $"Sitemap category {suffix}" };
        dbContext.Categories.Add(category);
        await dbContext.SaveChangesAsync();

        var offering = new Offering { Name = $"Sitemap service {suffix}", CategoryId = category.Id };
        dbContext.Offerings.Add(offering);
        await dbContext.SaveChangesAsync();
        return offering;
    }

    private static Provider NewProvider(ProviderStatus status, Offering offering)
    {
        var now = DateTime.UtcNow;
        return new Provider
        {
            Type = ProviderType.Individual,
            DisplayName = "Sitemap Test",
            FirstName = "Sitemap",
            LastName = "Test",
            Status = status,
            FirstPublishedAt = status == ProviderStatus.Published ? now : null,
            CreatedAt = now,
            UpdatedAt = now,
            Contact = new ProviderContact { PhoneNumber = $"+549228{Random.Shared.Next(1_000_000, 9_999_999)}" },
            Offerings = [new ProviderOffering { Offering = offering, CreatedAt = now }]
        };
    }
}
