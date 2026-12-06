using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Azul.Api.Data;
using Azul.Api.DTOs.Auth;
using Azul.Api.Entities;
using Azul.Api.Tests.Auth;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Azul.Api.Tests.Launch;

// Prelaunch page: the counters (categories and total), the switch that hides the public catalog, and the waitlist.
// The database is shared by every test, so the counters are checked as differences, never as absolute numbers.
[Collection(ApiCollection.Name)]
public class PrelaunchTests(AuthApiFactory factory)
{
    private const string WaitlistUrl = "/api/waitlist";
    private const string AdminWaitlistUrl = "/api/admin/waitlist";

    // ---------- Counters ----------

    [Fact]
    public async Task Category_count_counts_each_published_ficha_once_and_skips_pending_ones()
    {
        var (categoryId, offeringIds) = await CategoryWithTwoOfferingsAsync();
        var client = factory.CreateClient();
        var before = await CategoryCountAsync(client, categoryId);

        await AddProviderAsync(ProviderStatus.Published, offeringIds);
        await AddProviderAsync(ProviderStatus.Pending, offeringIds);

        Assert.Equal(before + 1, await CategoryCountAsync(client, categoryId));
    }

    [Fact]
    public async Task Category_by_id_has_the_same_count()
    {
        var (categoryId, offeringIds) = await CategoryWithTwoOfferingsAsync();
        await AddProviderAsync(ProviderStatus.Published, offeringIds);
        var client = factory.CreateClient();

        var one = await client.GetFromJsonAsync<JsonElement>($"/api/categories/{categoryId}");

        Assert.Equal(await CategoryCountAsync(client, categoryId), one.GetProperty("publishedProvidersCount").GetInt32());
    }

    [Fact]
    public async Task Provider_count_counts_only_published_fichas()
    {
        var (_, offeringIds) = await CategoryWithTwoOfferingsAsync();
        var client = factory.CreateClient();
        var before = await PublishedCountAsync(client);

        await AddProviderAsync(ProviderStatus.Published, offeringIds);
        await AddProviderAsync(ProviderStatus.Pending, offeringIds);
        await AddProviderAsync(ProviderStatus.Suspended, offeringIds);

        Assert.Equal(before + 1, await PublishedCountAsync(client));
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
    [InlineData("/api/providers/count")]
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
    public async Task Joining_stores_the_email_trimmed_and_lowercase_once()
    {
        var token = Token();
        var client = factory.CreateClient();

        var first = await client.PostAsJsonAsync(WaitlistUrl, new { email = $"  Ana.{token}@Test.com " });
        var second = await client.PostAsJsonAsync(WaitlistUrl, new { email = $"ana.{token}@test.com" });

        Assert.Equal(HttpStatusCode.NoContent, first.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, second.StatusCode);
        var row = Assert.Single(await LoadEntriesAsync(token));
        Assert.Equal($"ana.{token}@test.com", row.Email);
        Assert.False(string.IsNullOrWhiteSpace(row.ConsentVersion));
    }

    [Fact]
    public async Task Joining_with_the_honeypot_filled_answers_204_and_stores_nothing()
    {
        var token = Token();

        var response = await factory.CreateClient().PostAsJsonAsync(
            WaitlistUrl, new { email = $"{token}@test.com", website = "http://spam.example" });

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Empty(await LoadEntriesAsync(token));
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
    public async Task The_waitlist_is_only_for_the_admin()
    {
        var anonymous = await factory.CreateClient().GetAsync(AdminWaitlistUrl);
        var user = await (await SignedInClientAsync()).GetAsync(AdminWaitlistUrl);

        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, user.StatusCode);
    }

    [Fact]
    public async Task The_admin_lists_the_waitlist_and_can_empty_it()
    {
        var token = Token();
        await factory.CreateClient().PostAsJsonAsync(WaitlistUrl, new { email = $"{token}@test.com" });
        var admin = await SignedInClientAsync("admin");

        var list = await admin.GetFromJsonAsync<JsonElement>(AdminWaitlistUrl);
        Assert.Contains(list.EnumerateArray(), e => e.GetProperty("email").GetString() == $"{token}@test.com");

        var deleted = await admin.DeleteAsync(AdminWaitlistUrl);

        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        Assert.Empty(await LoadEntriesAsync(token));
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

    private static async Task<int> CategoryCountAsync(HttpClient client, int categoryId)
    {
        var all = await client.GetFromJsonAsync<JsonElement>("/api/categories");
        return all.EnumerateArray()
            .Single(c => c.GetProperty("id").GetInt32() == categoryId)
            .GetProperty("publishedProvidersCount").GetInt32();
    }

    private static async Task<int> PublishedCountAsync(HttpClient client)
    {
        var count = await client.GetFromJsonAsync<JsonElement>("/api/providers/count");
        return count.GetProperty("published").GetInt32();
    }

    private async Task<List<WaitlistEntry>> LoadEntriesAsync(string token)
    {
        using var scope = factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await dbContext.WaitlistEntries.Where(w => w.Email.Contains(token)).ToListAsync();
    }

    private static async Task<string?> ReadCodeAsync(HttpResponseMessage response)
    {
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return json.RootElement.TryGetProperty("code", out var code) ? code.GetString() : null;
    }
}
