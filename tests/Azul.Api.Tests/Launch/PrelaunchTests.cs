using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Azul.Api.Data;
using Azul.Api.DTOs.Auth;
using Azul.Api.Entities;
using Azul.Api.Tests.Auth;
using Azul.Api.Common.Exceptions;
using Azul.Api.Services.Waitlist;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Azul.Api.Tests.Launch;

// Prelaunch page: the counters (GET /api/prelaunch), the switch that hides the public catalog, and the waitlist.
// The database is shared by every test, so the counters are checked as differences, never as absolute numbers.
[Collection(ApiCollection.Name)]
public class PrelaunchTests(AuthApiFactory factory)
{
    private const string WaitlistUrl = "/api/waitlist";

    // ---------- Counters (GET /api/prelaunch) ----------

    [Fact]
    public async Task Category_count_counts_each_published_ficha_once_and_skips_pending_ones()
    {
        var (categoryId, offeringIds) = await CategoryWithTwoOfferingsAsync();
        var client = factory.CreateClient();
        var before = CategoryPublished(await GetPrelaunchAsync(client), categoryId);

        await AddProviderAsync(ProviderStatus.Published, offeringIds);
        await AddProviderAsync(ProviderStatus.Pending, offeringIds);

        Assert.Equal(before + 1, CategoryPublished(await GetPrelaunchAsync(client), categoryId));
    }

    [Fact]
    public async Task Total_counts_only_published_fichas()
    {
        var (_, offeringIds) = await CategoryWithTwoOfferingsAsync();
        var client = factory.CreateClient();
        var before = (await GetPrelaunchAsync(client)).GetProperty("published").GetInt32();

        await AddProviderAsync(ProviderStatus.Published, offeringIds);
        await AddProviderAsync(ProviderStatus.Pending, offeringIds);
        await AddProviderAsync(ProviderStatus.Suspended, offeringIds);

        Assert.Equal(before + 1, (await GetPrelaunchAsync(client)).GetProperty("published").GetInt32());
    }

    [Fact]
    public async Task The_opening_rule_comes_from_the_config_and_the_percent_stops_at_100()
    {
        var (categoryId, offeringIds) = await CategoryWithTwoOfferingsAsync();
        await AddProviderAsync(ProviderStatus.Published, offeringIds);
        await AddProviderAsync(ProviderStatus.Published, offeringIds);
        var client = factory.WithWebHostBuilder(b =>
        {
            b.UseSetting("Launch:CategoriesToOpen", "3");
            b.UseSetting("Launch:ProvidersPerCategory", "1");
        }).CreateClient();

        var prelaunch = await GetPrelaunchAsync(client);

        Assert.Equal(3, prelaunch.GetProperty("categoriesToOpen").GetInt32());
        Assert.Equal(1, prelaunch.GetProperty("providersPerCategory").GetInt32());
        var category = Category(prelaunch, categoryId);
        Assert.True(category.GetProperty("published").GetInt32() >= 2);
        Assert.Equal(100, category.GetProperty("percent").GetInt32());
        Assert.True(prelaunch.GetProperty("readyCategories").GetInt32() >= 1);
    }

    [Fact]
    public async Task The_percent_is_published_compared_with_the_goal()
    {
        var client = factory.WithWebHostBuilder(b => b.UseSetting("Launch:ProvidersPerCategory", "100000")).CreateClient();

        var prelaunch = await GetPrelaunchAsync(client);

        Assert.All(prelaunch.GetProperty("categories").EnumerateArray(), c =>
            Assert.Equal(c.GetProperty("published").GetInt32() * 100 / 100000, c.GetProperty("percent").GetInt32()));
        Assert.Equal(0, prelaunch.GetProperty("readyCategories").GetInt32());
    }

    [Fact]
    public async Task The_candidates_are_the_categories_with_the_most_fichas_and_set_the_progress()
    {
        var (_, offeringIds) = await CategoryWithTwoOfferingsAsync();
        await AddProviderAsync(ProviderStatus.Published, offeringIds);
        var client = factory.WithWebHostBuilder(b =>
        {
            b.UseSetting("Launch:CategoriesToOpen", "2");
            b.UseSetting("Launch:ProvidersPerCategory", "3");
        }).CreateClient();

        var prelaunch = await GetPrelaunchAsync(client);

        var categories = prelaunch.GetProperty("categories").EnumerateArray().ToList();
        var counts = categories.Select(c => c.GetProperty("published").GetInt32()).ToList();
        Assert.Equal(counts.OrderByDescending(n => n), counts);
        var candidates = categories.Where(c => c.GetProperty("isCandidate").GetBoolean()).ToList();
        Assert.Equal(2, candidates.Count);
        Assert.Equal(categories.Take(2).Select(c => c.GetProperty("id").GetInt32()),
            candidates.Select(c => c.GetProperty("id").GetInt32()));
        var reached = candidates.Sum(c => Math.Min(3, c.GetProperty("published").GetInt32()));
        Assert.Equal(6 - reached, prelaunch.GetProperty("missingProviders").GetInt32());
        Assert.Equal(reached * 100 / 6, prelaunch.GetProperty("percent").GetInt32());
    }

    [Fact]
    public async Task An_excluded_category_is_left_out_of_the_counters()
    {
        var (categoryId, offeringIds) = await CategoryWithTwoOfferingsAsync();
        await AddProviderAsync(ProviderStatus.Published, offeringIds);
        string name;
        using (var scope = factory.Services.CreateScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            name = await dbContext.Categories.Where(c => c.Id == categoryId).Select(c => c.Name).FirstAsync();
        }
        var client = factory.WithWebHostBuilder(b => b.UseSetting("Launch:ExcludedCategories:0", name)).CreateClient();

        var prelaunch = await GetPrelaunchAsync(client);

        Assert.DoesNotContain(prelaunch.GetProperty("categories").EnumerateArray(),
            c => c.GetProperty("id").GetInt32() == categoryId);
    }

    [Fact]
    public async Task Latest_lists_the_newest_published_fichas_without_contact_data()
    {
        var (categoryId, offeringIds) = await CategoryWithTwoOfferingsAsync();
        await AddProviderAsync(ProviderStatus.Published, offeringIds);
        var newest = await AddProviderAsync(ProviderStatus.Published, offeringIds);
        var pending = await AddProviderAsync(ProviderStatus.Pending, offeringIds);
        var client = factory.WithWebHostBuilder(b => b.UseSetting("Launch:LatestCount", "2")).CreateClient();

        var latest = (await GetPrelaunchAsync(client)).GetProperty("latest").EnumerateArray().ToList();

        Assert.Equal(2, latest.Count);
        Assert.Equal(newest, latest[0].GetProperty("id").GetInt32());
        Assert.DoesNotContain(latest, p => p.GetProperty("id").GetInt32() == pending);
        Assert.False(latest[0].TryGetProperty("phoneNumber", out _));
        var categoryName = Category(await GetPrelaunchAsync(client), categoryId).GetProperty("name").GetString();
        Assert.Equal(categoryName, latest[0].GetProperty("categoryName").GetString());
    }

    // ---------- Prelaunch switch ----------

    [Theory]
    [InlineData("/api/search?text=plomero")]
    [InlineData("/api/catalog/initialize")]
    [InlineData("/api/providers/featured")]
    [InlineData("/api/offerings/1/providers")]
    public async Task During_prelaunch_the_public_catalog_answers_404_not_available_yet(string url)
    {
        var response = await PrelaunchClient().GetAsync(url);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("not_available_yet", await ReadCodeAsync(response));
    }

    [Fact]
    public async Task During_prelaunch_a_published_ficha_is_not_public()
    {
        var (_, offeringIds) = await CategoryWithTwoOfferingsAsync();
        var providerId = await AddProviderAsync(ProviderStatus.Published, offeringIds);

        var response = await PrelaunchClient().GetAsync($"/api/providers/{providerId}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("not_available_yet", await ReadCodeAsync(response));
    }

    [Theory]
    [InlineData("/api/categories")]
    [InlineData("/api/categories/1")]
    [InlineData("/api/categories/1/offerings")]
    [InlineData("/api/offerings?text=plom")]
    [InlineData("/api/prelaunch")]
    public async Task During_prelaunch_the_catalog_and_the_counters_stay_open(string url)
    {
        var response = await PrelaunchClient().GetAsync(url);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task During_prelaunch_the_waitlist_stays_open()
    {
        var response = await PrelaunchClient().PostAsJsonAsync(WaitlistUrl, new { email = $"{Token()}@test.com" });

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    [Fact]
    public async Task Without_prelaunch_the_public_catalog_works()
    {
        var response = await factory.CreateClient().GetAsync("/api/catalog/initialize");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    // ---------- Waitlist ----------

    [Fact]
    public async Task Joining_sends_the_email_trimmed_and_lowercase_to_the_list()
    {
        var token = Token();

        var response = await factory.CreateClient().PostAsJsonAsync(WaitlistUrl, new { email = $"  Ana.{token}@Test.com " });

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Contains($"ana.{token}@test.com", factory.Waitlist.Emails);
    }

    [Fact]
    public async Task Joining_with_the_honeypot_filled_answers_204_and_sends_nothing()
    {
        var token = Token();

        var response = await factory.CreateClient().PostAsJsonAsync(
            WaitlistUrl, new { email = $"{token}@test.com", website = "http://spam.example" });

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.DoesNotContain(factory.Waitlist.Emails, e => e.Contains(token));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("ana")]
    [InlineData("ana@")]
    public async Task Joining_with_an_invalid_email_returns_400(string email)
    {
        var response = await factory.CreateClient().PostAsJsonAsync(WaitlistUrl, new { email });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("validation.failed", await ReadCodeAsync(response));
    }

    [Fact]
    public async Task When_the_list_fails_the_api_answers_503_waitlist_unavailable()
    {
        var client = factory.WithWebHostBuilder(b => b.ConfigureTestServices(services =>
            services.AddSingleton<IWaitlistSubscriber>(new FailingWaitlistSubscriber()))).CreateClient();

        var response = await client.PostAsJsonAsync(WaitlistUrl, new { email = $"{Token()}@test.com" });

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Equal("waitlist_unavailable", await ReadCodeAsync(response));
    }

    // ---------- Helpers ----------

    private static string Token() => Guid.NewGuid().ToString("N")[..16];

    private HttpClient PrelaunchClient() =>
        factory.WithWebHostBuilder(b => b.UseSetting("Launch:IsPrelaunch", "true")).CreateClient();

    private async Task<HttpClient> SignedInClientAsync(string? subject = null)
    {
        var client = factory.CreateClient();
        var token = FakeGoogleTokenValidator.TokenFor(subject ?? Guid.NewGuid().ToString("N"));
        (await client.PostAsJsonAsync("/api/auth/google", new GoogleSignInDto(token))).EnsureSuccessStatusCode();
        return client;
    }

    // A seeded category with at least two services.
    private async Task<(int CategoryId, int[] OfferingIds)> CategoryWithTwoOfferingsAsync()
    {
        using var scope = factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var category = await dbContext.Categories
            .Where(c => c.Offerings.Count >= 2)
            .OrderBy(c => c.Id)
            .Select(c => new { c.Id, OfferingIds = c.Offerings.OrderBy(o => o.Id).Select(o => o.Id).Take(2).ToArray() })
            .FirstAsync();
        return (category.Id, category.OfferingIds);
    }

    // Straight into the database: the signup and the admin flow have their own tests.
    private async Task<int> AddProviderAsync(ProviderStatus status, int[] offeringIds)
    {
        using var scope = factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var now = DateTime.UtcNow;
        var provider = new Provider
        {
            Type = ProviderType.Individual,
            DisplayName = $"Prelaunch {Token()}",
            FirstName = "Prelaunch",
            LastName = "Test",
            Status = status,
            FirstPublishedAt = status == ProviderStatus.Published ? now : null,
            CreatedAt = now,
            UpdatedAt = now,
            Contact = new ProviderContact { PhoneNumber = $"+549228{Random.Shared.Next(1_000_000, 9_999_999)}" },
            Offerings = offeringIds.Select(id => new ProviderOffering { OfferingId = id, CreatedAt = now }).ToList()
        };
        dbContext.Providers.Add(provider);
        await dbContext.SaveChangesAsync();
        return provider.Id;
    }

    private static async Task<JsonElement> GetPrelaunchAsync(HttpClient client) =>
        await client.GetFromJsonAsync<JsonElement>("/api/prelaunch");

    private static JsonElement Category(JsonElement prelaunch, int categoryId) =>
        prelaunch.GetProperty("categories").EnumerateArray().Single(c => c.GetProperty("id").GetInt32() == categoryId);

    private static int CategoryPublished(JsonElement prelaunch, int categoryId) =>
        Category(prelaunch, categoryId).GetProperty("published").GetInt32();

    private static async Task<string?> ReadCodeAsync(HttpResponseMessage response)
    {
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return json.RootElement.TryGetProperty("code", out var code) ? code.GetString() : null;
    }
}

// Answers like Brevo when it is down.
file class FailingWaitlistSubscriber : IWaitlistSubscriber
{
    public Task SubscribeAsync(string email) =>
        throw new ServiceUnavailableException("waitlist_unavailable", "Brevo is down.");
}
