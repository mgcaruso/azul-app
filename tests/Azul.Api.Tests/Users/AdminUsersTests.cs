using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Azul.Api.Common.Pagination;
using Azul.Api.DTOs.Auth;
using Azul.Api.DTOs.Users;
using Azul.Api.Entities;
using Azul.Api.Tests.Auth;

namespace Azul.Api.Tests.Users;

// The whole collection shares one database, so each test finds its own users by their unique subject
// (it is part of the email) instead of counting every row.
[Collection(ApiCollection.Name)]
public class AdminUsersTests(AuthApiFactory factory)
{
    private const string UsersUrl = "/api/admin/users";
    private const string SummaryUrl = "/api/admin/users/summary";

    [Fact]
    public async Task Without_session_returns_401()
    {
        var client = factory.CreateClient();

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync(UsersUrl)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync(SummaryUrl)).StatusCode);
    }

    [Fact]
    public async Task Regular_user_gets_403()
    {
        var client = factory.CreateClient();
        await SignInAsync(client, NewSubject());

        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync(UsersUrl)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync(SummaryUrl)).StatusCode);
    }

    [Fact]
    public async Task Lists_a_new_user_without_ficha()
    {
        var subject = NewSubject();
        var me = await SignInAsync(factory.CreateClient(), subject, "Beto Prueba");
        var admin = await SignInAdminAsync();

        var page = await GetPageAsync(admin, $"?text={subject}");

        var user = Assert.Single(page.Items);
        Assert.Equal(me.Id, user.Id);
        Assert.Equal("Beto Prueba", user.DisplayName);
        Assert.Equal($"{subject}@test.com", user.Email);
        Assert.True(user.HasGoogleLogin);
        Assert.False(user.IsAdmin);
        Assert.Null(user.Provider);
    }

    [Fact]
    public async Task Shows_the_ficha_and_its_status()
    {
        var subject = NewSubject();
        var owner = factory.CreateClient();
        await SignInAsync(owner, subject);
        (await owner.PostAsJsonAsync("/api/providers", NewProvider())).EnsureSuccessStatusCode();
        var admin = await SignInAdminAsync();

        var user = Assert.Single((await GetPageAsync(admin, $"?text={subject}")).Items);

        Assert.NotNull(user.Provider);
        Assert.Equal(ProviderStatus.Pending, user.Provider.Status);
        Assert.Equal("Ana Test", user.Provider.DisplayName);
    }

    [Fact]
    public async Task HasProvider_filters_users_with_and_without_ficha()
    {
        var withFicha = NewSubject();
        var owner = factory.CreateClient();
        await SignInAsync(owner, withFicha);
        (await owner.PostAsJsonAsync("/api/providers", NewProvider())).EnsureSuccessStatusCode();
        var withoutFicha = NewSubject();
        await SignInAsync(factory.CreateClient(), withoutFicha);
        var admin = await SignInAdminAsync();

        Assert.Empty((await GetPageAsync(admin, $"?text={withFicha}&hasProvider=false")).Items);
        Assert.Single((await GetPageAsync(admin, $"?text={withFicha}&hasProvider=true")).Items);
        Assert.Single((await GetPageAsync(admin, $"?text={withoutFicha}&hasProvider=false")).Items);
        Assert.Empty((await GetPageAsync(admin, $"?text={withoutFicha}&hasProvider=true")).Items);
    }

    [Fact]
    public async Task IsAdmin_marks_and_filters_admins()
    {
        var subject = NewSubject();
        await SignInAsync(factory.CreateClient(), subject);
        var admin = await SignInAdminAsync();

        var admins = await GetPageAsync(admin, "?isAdmin=true&pageSize=50");

        Assert.Contains(admins.Items, u => u.Email == "admin@test.com" && u.IsAdmin);
        Assert.All(admins.Items, u => Assert.True(u.IsAdmin));
        Assert.Empty((await GetPageAsync(admin, $"?text={subject}&isAdmin=true")).Items);
    }

    [Fact]
    public async Task Newest_users_come_first()
    {
        var admin = await SignInAdminAsync();
        var first = await SignInAsync(factory.CreateClient(), NewSubject());
        var second = await SignInAsync(factory.CreateClient(), NewSubject());

        var page = await GetPageAsync(admin, "?pageSize=2");

        Assert.Equal([second.Id, first.Id], page.Items.Select(u => u.Id));
        Assert.True(page.HasMore);
    }

    [Fact]
    public async Task Summary_counts_new_users_since_a_date()
    {
        var admin = await SignInAdminAsync();
        var since = DateTimeOffset.UtcNow;
        var owner = factory.CreateClient();
        await SignInAsync(owner, NewSubject());
        (await owner.PostAsJsonAsync("/api/providers", NewProvider())).EnsureSuccessStatusCode();
        await SignInAsync(factory.CreateClient(), NewSubject());

        var summary = await admin.GetFromJsonAsync<AdminUserSummaryDto>(
            $"{SummaryUrl}?since={Uri.EscapeDataString(since.ToString("O"))}");

        Assert.NotNull(summary);
        Assert.Equal(2, summary.NewSince);
        Assert.Equal(1, summary.NewWithoutProviderSince);
        Assert.Equal(summary.Total, summary.WithProvider + summary.WithoutProvider);
        Assert.True(summary.WithProvider >= 1);

        var listed = await GetPageAsync(admin, $"?since={Uri.EscapeDataString(since.ToString("O"))}&hasProvider=false");
        Assert.Single(listed.Items);
    }

    [Fact]
    public async Task Summary_without_date_leaves_the_new_counters_empty()
    {
        var admin = await SignInAdminAsync();

        var summary = await admin.GetFromJsonAsync<AdminUserSummaryDto>(SummaryUrl);

        Assert.NotNull(summary);
        Assert.True(summary.Total >= 1);
        Assert.Null(summary.NewSince);
        Assert.Null(summary.NewWithoutProviderSince);
    }

    [Fact]
    public async Task Page_size_over_the_limit_returns_400()
    {
        var admin = await SignInAdminAsync();

        var response = await admin.GetAsync($"{UsersUrl}?pageSize=500");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    private static string NewSubject() => Guid.NewGuid().ToString("N");

    private async Task<HttpClient> SignInAdminAsync()
    {
        var client = factory.CreateClient();
        await SignInAsync(client, "admin");
        return client;
    }

    private static async Task<MeDto> SignInAsync(HttpClient client, string subject, string name = "Ana Test")
    {
        var response = await client.PostAsJsonAsync("/api/auth/google",
            new GoogleSignInDto(FakeGoogleTokenValidator.TokenFor(subject, name)));
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<MeDto>())!;
    }

    private static async Task<PagedResult<AdminUserListItemDto>> GetPageAsync(HttpClient client, string queryString)
    {
        var response = await client.GetAsync($"{UsersUrl}{queryString}");
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<PagedResult<AdminUserListItemDto>>(JsonOptions))!;
    }

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    private static object NewProvider() => new
    {
        type = "Individual",
        firstName = "Ana",
        lastName = "Test",
        phoneNumber = $"+549228{Random.Shared.Next(1_000_000, 9_999_999)}",
        offeringIds = new[] { 1 },
        acceptedTerms = true
    };
}
