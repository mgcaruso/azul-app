using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Azul.Api.Data;
using Azul.Api.DTOs.Auth;
using Azul.Api.Entities;
using Azul.Api.Tests.Auth;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Azul.Api.Tests.Providers;

// PUT and DELETE /api/me/provider: the signed-in owner edits or removes their own ficha.
[Collection(ApiCollection.Name)]
public class MyProviderEditTests(AuthApiFactory factory)
{
    private const string MyProviderUrl = "/api/me/provider";

    // ---------- PUT ----------

    [Fact]
    public async Task Update_without_session_returns_401()
    {
        var response = await factory.CreateClient().PutAsJsonAsync(MyProviderUrl, ProviderBody());

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Update_without_ficha_returns_404()
    {
        var client = await SignedInClientAsync();

        var response = await client.PutAsJsonAsync(MyProviderUrl, ProviderBody());

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("not_found", await ReadCodeAsync(response));
    }

    [Fact]
    public async Task Update_with_invalid_data_returns_400_and_changes_nothing()
    {
        var (client, providerId) = await ClientWithProviderAsync();

        var response = await client.PutAsJsonAsync(MyProviderUrl, ProviderBody(phoneNumber: null, lastName: "Changed"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("validation.failed", await ReadCodeAsync(response));
        Assert.Equal("Ana Test", (await LoadProviderAsync(providerId)).DisplayName);
    }

    [Fact]
    public async Task Update_pending_ficha_saves_the_changes_and_stays_pending()
    {
        var (client, providerId) = await ClientWithProviderAsync();

        var response = await client.PutAsJsonAsync(MyProviderUrl, ProviderBody(lastName: "Edited"));

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        var provider = await LoadProviderAsync(providerId);
        Assert.Equal("Ana Edited", provider.DisplayName);
        Assert.Equal(ProviderStatus.Pending, provider.Status);
    }

    [Fact]
    public async Task Update_without_photo_key_keeps_the_current_photo()
    {
        var (client, providerId) = await ClientWithProviderAsync();
        await WithDbAsync(db => db.Providers.Where(p => p.Id == providerId)
            .ExecuteUpdateAsync(s => s.SetProperty(p => p.PhotoKey, "providers/1/x.webp")));

        var response = await client.PutAsJsonAsync(MyProviderUrl, ProviderBody(lastName: "Edited"));

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal("providers/1/x.webp", (await LoadProviderAsync(providerId)).PhotoKey);
    }

    [Fact]
    public async Task Update_ignores_a_photo_key_sent_by_the_owner()
    {
        var (client, providerId) = await ClientWithProviderAsync();
        await WithDbAsync(db => db.Providers.Where(p => p.Id == providerId)
            .ExecuteUpdateAsync(s => s.SetProperty(p => p.PhotoKey, "providers/1/x.webp")));

        var response = await client.PutAsJsonAsync(MyProviderUrl, ProviderBody(photoKey: "providers/2/someone-else.webp"));

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal("providers/1/x.webp", (await LoadProviderAsync(providerId)).PhotoKey);
    }

    [Fact]
    public async Task Get_mine_returns_first_and_last_name_of_an_individual()
    {
        var (client, _) = await ClientWithProviderAsync();

        var mine = await client.GetFromJsonAsync<JsonElement>(MyProviderUrl);

        Assert.Equal("Ana Test", mine.GetProperty("displayName").GetString());
        Assert.Equal("Ana", mine.GetProperty("firstName").GetString());
        Assert.Equal("Test", mine.GetProperty("lastName").GetString());
    }

    [Fact]
    public async Task Update_published_ficha_stays_published()
    {
        var (client, providerId) = await ClientWithProviderAsync();
        await SetStatusAsync(providerId, ProviderStatus.Published);

        var response = await client.PutAsJsonAsync(MyProviderUrl, ProviderBody(lastName: "Edited"));

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        var provider = await LoadProviderAsync(providerId);
        Assert.Equal("Ana Edited", provider.DisplayName);
        Assert.Equal(ProviderStatus.Published, provider.Status);
    }

    [Theory]
    [InlineData(ProviderStatus.Suspended)]
    [InlineData(ProviderStatus.Rejected)]
    public async Task Update_suspended_or_rejected_ficha_returns_409(ProviderStatus status)
    {
        var (client, providerId) = await ClientWithProviderAsync();
        await SetStatusAsync(providerId, status);

        var response = await client.PutAsJsonAsync(MyProviderUrl, ProviderBody(lastName: "Edited"));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("invalid_status_transition", await ReadCodeAsync(response));
        Assert.Equal("Ana Test", (await LoadProviderAsync(providerId)).DisplayName);
    }

    [Fact]
    public async Task Update_only_changes_the_ficha_of_the_signed_in_user()
    {
        var (_, anaProviderId) = await ClientWithProviderAsync();
        var (beto, betoProviderId) = await ClientWithProviderAsync();

        await beto.PutAsJsonAsync(MyProviderUrl, ProviderBody(lastName: "Beto"));

        Assert.Equal("Ana Test", (await LoadProviderAsync(anaProviderId)).DisplayName);
        Assert.Equal("Ana Beto", (await LoadProviderAsync(betoProviderId)).DisplayName);
    }

    [Fact]
    public async Task Update_with_a_new_phone_revokes_the_old_consent_and_records_a_new_one()
    {
        var (client, providerId) = await ClientWithProviderAsync();
        var before = await LoadConsentsAsync(providerId);

        await client.PutAsJsonAsync(MyProviderUrl, ProviderBody(phoneNumber: RandomPhone()));

        var after = await LoadConsentsAsync(providerId);
        Assert.Equal(2, after.Count);
        var old = after.Single(c => c.Id == before.Single().Id);
        Assert.NotNull(old.RevokedAt);
        var active = after.Single(c => c.RevokedAt == null);
        Assert.NotEqual(old.PhoneHash, active.PhoneHash);
    }

    [Fact]
    public async Task Update_with_the_same_phone_keeps_the_consent()
    {
        var phone = RandomPhone();
        var (client, providerId) = await ClientWithProviderAsync(phone);

        await client.PutAsJsonAsync(MyProviderUrl, ProviderBody(phoneNumber: phone, lastName: "Edited"));

        var consent = Assert.Single(await LoadConsentsAsync(providerId));
        Assert.Null(consent.RevokedAt);
    }

    [Fact]
    public async Task My_ficha_returns_the_main_category()
    {
        var (client, _) = await ClientWithProviderAsync();
        var expectedCategoryId = await CategoryIdOfOfferingAsync(OfferingId);

        using var json = JsonDocument.Parse(await client.GetStringAsync(MyProviderUrl));

        Assert.Equal(expectedCategoryId, json.RootElement.GetProperty("mainCategory").GetProperty("id").GetInt32());
    }

    [Fact]
    public async Task Consent_is_linked_to_the_account_that_created_the_ficha()
    {
        var (client, providerId) = await ClientWithProviderAsync();
        var me = await client.GetFromJsonAsync<MeDto>("/api/me");

        var consent = Assert.Single(await LoadConsentsAsync(providerId));

        Assert.Equal(me!.Id, consent.UserId);
    }

    [Fact]
    public async Task Renewed_consent_keeps_the_account_link()
    {
        var (client, providerId) = await ClientWithProviderAsync();
        var me = await client.GetFromJsonAsync<MeDto>("/api/me");

        await client.PutAsJsonAsync(MyProviderUrl, ProviderBody(phoneNumber: RandomPhone()));

        var consents = await LoadConsentsAsync(providerId);
        Assert.Equal(2, consents.Count);
        Assert.All(consents, c => Assert.Equal(me!.Id, c.UserId));
    }

    [Fact]
    public async Task Editing_links_an_old_consent_that_had_no_account()
    {
        var phone = RandomPhone();
        var (client, providerId) = await ClientWithProviderAsync(phone);
        await WithDbAsync(db => db.ProviderConsents
            .Where(c => c.ProviderId == providerId)
            .ExecuteUpdateAsync(s => s.SetProperty(c => c.UserId, (Guid?)null)));

        await client.PutAsJsonAsync(MyProviderUrl, ProviderBody(phoneNumber: phone, lastName: "Edited"));

        var consent = Assert.Single(await LoadConsentsAsync(providerId));
        Assert.NotNull(consent.UserId);
    }

    // ---------- DELETE ----------

    [Fact]
    public async Task Delete_without_session_returns_401()
    {
        var response = await factory.CreateClient().DeleteAsync(MyProviderUrl);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Delete_without_ficha_returns_404()
    {
        var client = await SignedInClientAsync();

        var response = await client.DeleteAsync(MyProviderUrl);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Theory]
    [InlineData(ProviderStatus.Pending)]
    [InlineData(ProviderStatus.Published)]
    [InlineData(ProviderStatus.Suspended)]
    [InlineData(ProviderStatus.Rejected)]
    public async Task Delete_works_in_any_status_and_then_the_ficha_is_gone(ProviderStatus status)
    {
        var (client, providerId) = await ClientWithProviderAsync();
        await SetStatusAsync(providerId, status);
        var consentId = (await LoadConsentsAsync(providerId)).Single().Id;

        var response = await client.DeleteAsync(MyProviderUrl);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(MyProviderUrl)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/api/providers/{providerId}")).StatusCode);
        var me = await client.GetFromJsonAsync<MeDto>("/api/me");
        Assert.False(me!.IsProvider);

        // The consent stays as a record, detached from the deleted ficha and no longer in force.
        var consent = await LoadConsentAsync(consentId);
        Assert.Null(consent.ProviderId);
        Assert.NotNull(consent.UserId);
        Assert.NotNull(consent.RevokedAt);
    }

    [Fact]
    public async Task Delete_only_removes_the_ficha_of_the_signed_in_user()
    {
        var (_, anaProviderId) = await ClientWithProviderAsync();
        var (beto, _) = await ClientWithProviderAsync();

        await beto.DeleteAsync(MyProviderUrl);

        Assert.Equal("Ana Test", (await LoadProviderAsync(anaProviderId)).DisplayName);
    }

    [Fact]
    public async Task After_delete_the_user_can_create_a_new_ficha()
    {
        var (client, _) = await ClientWithProviderAsync();
        await client.DeleteAsync(MyProviderUrl);

        var response = await client.PostAsJsonAsync("/api/providers", ProviderBody());

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    // ---------- Helpers ----------

    private const int OfferingId = 1;

    // A client signed in as a new user (each test uses its own, so fichas don't clash).
    private async Task<HttpClient> SignedInClientAsync()
    {
        var client = factory.CreateClient();
        var token = FakeGoogleTokenValidator.TokenFor(Guid.NewGuid().ToString("N"));
        var signIn = await client.PostAsJsonAsync("/api/auth/google", new GoogleSignInDto(token));
        signIn.EnsureSuccessStatusCode();
        return client;
    }

    private async Task<(HttpClient Client, int ProviderId)> ClientWithProviderAsync(string? phoneNumber = null)
    {
        var client = await SignedInClientAsync();
        var response = await client.PostAsJsonAsync("/api/providers", ProviderBody(phoneNumber: phoneNumber ?? RandomPhone()));
        response.EnsureSuccessStatusCode();
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return (client, json.RootElement.GetProperty("id").GetInt32());
    }

    // A different phone each time: there is a cap on fichas per number.
    private static string RandomPhone() => $"+549228{Random.Shared.Next(1_000_000, 9_999_999)}";

    // phoneNumber defaults to a random one; pass null explicitly to send no phone at all.
    private static object ProviderBody(string? phoneNumber = "random", string lastName = "Test", string? photoKey = null) => new
    {
        type = "Individual",
        firstName = "Ana",
        lastName,
        photoKey,
        phoneNumber = phoneNumber == "random" ? RandomPhone() : phoneNumber,
        offeringIds = new[] { OfferingId },
        acceptedTerms = true
    };

    // Changes the status straight in the database, so each test can start from the status it needs.
    private async Task SetStatusAsync(int providerId, ProviderStatus status)
    {
        await WithDbAsync(db => db.Providers
            .Where(p => p.Id == providerId)
            .ExecuteUpdateAsync(s => s
                .SetProperty(p => p.Status, status)
                .SetProperty(p => p.FirstPublishedAt, DateTime.UtcNow)));
    }

    private Task<Provider> LoadProviderAsync(int providerId)
        => WithDbAsync(db => db.Providers.AsNoTracking().SingleAsync(p => p.Id == providerId));

    private Task<List<ProviderConsent>> LoadConsentsAsync(int providerId)
        => WithDbAsync(db => db.ProviderConsents.AsNoTracking().Where(c => c.ProviderId == providerId).ToListAsync());

    private Task<ProviderConsent> LoadConsentAsync(int consentId)
        => WithDbAsync(db => db.ProviderConsents.AsNoTracking().SingleAsync(c => c.Id == consentId));

    private Task<int> CategoryIdOfOfferingAsync(int offeringId)
        => WithDbAsync(db => db.Offerings.Where(o => o.Id == offeringId).Select(o => o.CategoryId).SingleAsync());

    private async Task<T> WithDbAsync<T>(Func<AppDbContext, Task<T>> query)
    {
        using var scope = factory.Services.CreateScope();
        return await query(scope.ServiceProvider.GetRequiredService<AppDbContext>());
    }

    private static async Task<string?> ReadCodeAsync(HttpResponseMessage response)
    {
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return json.RootElement.TryGetProperty("code", out var code) ? code.GetString() : null;
    }
}
