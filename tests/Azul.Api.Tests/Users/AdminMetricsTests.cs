using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Azul.Api.DTOs.Auth;
using Azul.Api.DTOs.Metrics;
using Azul.Api.Tests.Auth;

namespace Azul.Api.Tests.Users;

// The answer is cached for 5 minutes and the collection shares one database, so these tests check
// access and shape, not exact counts.
[Collection(ApiCollection.Name)]
public class AdminMetricsTests(AuthApiFactory factory)
{
    private const string MetricsUrl = "/api/admin/metrics";

    [Fact]
    public async Task Without_session_returns_401()
    {
        var client = factory.CreateClient();

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync(MetricsUrl)).StatusCode);
    }

    [Fact]
    public async Task Regular_user_gets_403()
    {
        var client = factory.CreateClient();
        await SignInAsync(client, Guid.NewGuid().ToString("N"));

        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync(MetricsUrl)).StatusCode);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(366)]
    public async Task Days_out_of_range_returns_400(int days)
    {
        var admin = await SignInAdminAsync();

        Assert.Equal(HttpStatusCode.BadRequest, (await admin.GetAsync($"{MetricsUrl}?days={days}")).StatusCode);
    }

    [Fact]
    public async Task Admin_gets_eight_weeks_ending_this_week()
    {
        var admin = await SignInAdminAsync();

        var response = await admin.GetAsync($"{MetricsUrl}?days=30");
        response.EnsureSuccessStatusCode();
        var metrics = (await response.Content.ReadFromJsonAsync<AdminMetricsDto>(JsonOptions))!;

        Assert.Equal(30, metrics.Days);
        Assert.Equal(8, metrics.WeeklyNewProviders.Count);
        Assert.All(metrics.WeeklyNewProviders, w => Assert.Equal(DayOfWeek.Monday, w.WeekStart.DayOfWeek));
        Assert.True(metrics.WeeklyNewProviders[^1].WeekStart <= DateOnly.FromDateTime(DateTime.UtcNow.AddHours(-3)));
    }

    private async Task<HttpClient> SignInAdminAsync()
    {
        var client = factory.CreateClient();
        await SignInAsync(client, "admin");
        return client;
    }

    private static async Task SignInAsync(HttpClient client, string subject)
    {
        var response = await client.PostAsJsonAsync("/api/auth/google",
            new GoogleSignInDto(FakeGoogleTokenValidator.TokenFor(subject, "Ana Test")));
        response.EnsureSuccessStatusCode();
    }

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
}
