using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Azul.Api.Data;
using Azul.Api.DTOs.Auth;
using Azul.Api.Entities;
using Azul.Api.Tests.Auth;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Azul.Api.Tests.Notifications;

// Emails sent when a ficha is created (to the admin) and when it is published for the first time (to the owner).
[Collection(ApiCollection.Name)]
public class ProviderNotificationTests(AuthApiFactory factory)
{
    [Fact]
    public async Task Publishing_a_pending_ficha_emails_the_owner_once()
    {
        var subject = NewSubject();
        var providerId = await CreateProviderAsync(subject);

        var response = await PublishAsync(providerId);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        var notice = Assert.Single(PublishedFor(providerId));
        Assert.Equal($"{subject}@test.com", notice.Email);
        Assert.Equal("Ana", notice.Name);
        Assert.Equal("Ana Test", notice.ProviderName);
        Assert.Equal((await LoadProviderAsync(providerId)).PublicCode, notice.PublicCode);
    }

    [Fact]
    public async Task Publishing_an_already_published_ficha_returns_409_and_sends_nothing_more()
    {
        var providerId = await CreateProviderAsync(NewSubject());
        (await PublishAsync(providerId)).EnsureSuccessStatusCode();

        var again = await PublishAsync(providerId);

        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
        Assert.Single(PublishedFor(providerId));
    }

    [Fact]
    public async Task Publishing_again_after_a_suspension_sends_no_email()
    {
        var providerId = await CreateProviderAsync(NewSubject());
        (await PublishAsync(providerId)).EnsureSuccessStatusCode();
        (await (await AdminClientAsync()).PostAsync($"/api/admin/providers/{providerId}/suspend", null))
            .EnsureSuccessStatusCode();

        var republish = await PublishAsync(providerId);

        Assert.Equal(HttpStatusCode.NoContent, republish.StatusCode);
        Assert.Single(PublishedFor(providerId));
    }

    [Fact]
    public async Task Creating_a_ficha_emails_the_admin()
    {
        var providerId = await CreateProviderAsync(NewSubject());

        var notice = Assert.Single(factory.Notifier.NewProviders, n => n.ProviderId == providerId);
        Assert.Equal("Ana Test", notice.ProviderName);
    }

    [Fact]
    public async Task A_failing_email_does_not_stop_the_signup_or_the_publication()
    {
        try
        {
            factory.Notifier.Fail = true;

            var providerId = await CreateProviderAsync(NewSubject());
            var response = await PublishAsync(providerId);

            Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
            Assert.Equal(ProviderStatus.Published, (await LoadProviderAsync(providerId)).Status);
        }
        finally
        {
            factory.Notifier.Fail = false;
        }
    }

    // ---------- Helpers ----------

    private const int OfferingId = 1;
    private HttpClient? adminClient;

    private static string NewSubject() => Guid.NewGuid().ToString("N");

    private IEnumerable<Azul.Api.Services.Notifications.ProviderPublishedNotice> PublishedFor(int providerId)
        => factory.Notifier.Published.Where(n => n.ProviderId == providerId);

    private async Task<HttpResponseMessage> PublishAsync(int providerId)
        => await (await AdminClientAsync()).PostAsync($"/api/admin/providers/{providerId}/publish", null);

    private async Task<HttpClient> SignedInClientAsync(string subject)
    {
        var client = factory.CreateClient();
        var token = FakeGoogleTokenValidator.TokenFor(subject);
        (await client.PostAsJsonAsync("/api/auth/google", new GoogleSignInDto(token))).EnsureSuccessStatusCode();
        return client;
    }

    // Signed in as the bootstrap admin (see AuthApiFactory).
    private async Task<HttpClient> AdminClientAsync() => adminClient ??= await SignedInClientAsync("admin");

    private async Task<int> CreateProviderAsync(string subject)
    {
        var client = await SignedInClientAsync(subject);
        var response = await client.PostAsJsonAsync("/api/providers", new
        {
            type = "Individual",
            firstName = "Ana",
            lastName = "Test",
            phoneNumber = $"+549228{Random.Shared.Next(1_000_000, 9_999_999)}",
            offeringIds = new[] { OfferingId },
            acceptedTerms = true
        });
        response.EnsureSuccessStatusCode();
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return json.RootElement.GetProperty("id").GetInt32();
    }

    private async Task<Provider> LoadProviderAsync(int providerId)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await db.Providers.AsNoTracking().SingleAsync(p => p.Id == providerId);
    }
}
