using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Azul.Api.Common.PublicCodes;
using Azul.Api.Data;
using Azul.Api.Entities;
using Azul.Api.Tests.Auth;
using Microsoft.Extensions.DependencyInjection;

namespace Azul.Api.Tests.Providers;

// The public ficha is found by its short code (/api/providers/{code}); the numeric route stays for old links.
[Collection(ApiCollection.Name)]
public class ProviderPublicCodeTests(AuthApiFactory factory)
{
    [Fact]
    public void New_codes_have_eight_characters_start_with_a_letter_and_skip_look_alikes()
    {
        for (var i = 0; i < 1000; i++)
        {
            var code = PublicCodeGenerator.New();

            Assert.Equal(PublicCodeGenerator.Length, code.Length);
            Assert.Contains(code[0], PublicCodeGenerator.Letters);
            Assert.All(code, c => Assert.Contains(c, PublicCodeGenerator.Alphabet));
            Assert.DoesNotContain(code, c => "0Oo1lI".Contains(c));
        }
    }

    [Fact]
    public async Task Published_ficha_is_found_by_its_code()
    {
        var provider = await AddProviderAsync(ProviderStatus.Published);

        var json = await factory.CreateClient()
            .GetFromJsonAsync<JsonElement>($"/api/providers/{provider.PublicCode}");

        Assert.Equal(provider.Id, json.GetProperty("id").GetInt32());
        Assert.Equal(provider.PublicCode, json.GetProperty("publicCode").GetString());
    }

    [Fact]
    public async Task Old_numeric_route_returns_the_code_to_redirect_to()
    {
        var provider = await AddProviderAsync(ProviderStatus.Published);

        var json = await factory.CreateClient().GetFromJsonAsync<JsonElement>($"/api/providers/{provider.Id}");

        Assert.Equal(provider.PublicCode, json.GetProperty("publicCode").GetString());
    }

    [Fact]
    public async Task Unpublished_ficha_is_not_found_by_its_code()
    {
        var provider = await AddProviderAsync(ProviderStatus.Pending);

        var response = await factory.CreateClient().GetAsync($"/api/providers/{provider.PublicCode}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Unknown_code_returns_404()
    {
        var response = await factory.CreateClient().GetAsync("/api/providers/zzzzzzzz");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Featured_route_still_wins_over_the_code_route()
    {
        var response = await factory.CreateClient().GetAsync("/api/providers/featured");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var json = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(JsonValueKind.Array, json.ValueKind);
    }

    // Straight into the database: the signup and the admin flow have their own tests.
    private async Task<Provider> AddProviderAsync(ProviderStatus status)
    {
        using var scope = factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var now = DateTime.UtcNow;
        var provider = new Provider
        {
            Type = ProviderType.Individual,
            DisplayName = "Code Test",
            FirstName = "Code",
            LastName = "Test",
            Status = status,
            FirstPublishedAt = status == ProviderStatus.Published ? now : null,
            CreatedAt = now,
            UpdatedAt = now,
            Contact = new ProviderContact { PhoneNumber = $"+549228{Random.Shared.Next(1_000_000, 9_999_999)}" }
        };
        dbContext.Providers.Add(provider);
        await dbContext.SaveChangesAsync();
        return provider;
    }
}
