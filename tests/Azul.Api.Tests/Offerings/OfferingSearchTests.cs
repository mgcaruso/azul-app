using System.Net.Http.Json;
using System.Text.Json;
using Azul.Api.Data;
using Azul.Api.Entities;
using Azul.Api.Tests.Auth;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Azul.Api.Tests.Offerings;

// GET /api/offerings?text=: the services whose name starts with the text come first.
// The database is shared by every test, so each test searches for a unique token.
[Collection(ApiCollection.Name)]
public class OfferingSearchTests(AuthApiFactory factory)
{
    [Fact]
    public async Task Names_that_start_with_the_text_come_before_names_that_only_contain_it()
    {
        var token = Guid.NewGuid().ToString("N")[..8];
        // Alphabetically "Aa ..." would come first, but it only contains the token.
        await AddOfferingsAsync($"Aa {token} extra", $"{token} zeta", $"{token} alfa");

        var names = await SearchNamesAsync(token);

        Assert.Equal([$"{token} alfa", $"{token} zeta", $"Aa {token} extra"], names);
    }

    private async Task<string[]> SearchNamesAsync(string text)
    {
        var response = await factory.CreateClient()
            .GetFromJsonAsync<JsonElement>($"/api/offerings?text={Uri.EscapeDataString(text)}&pageSize=50");
        return response.GetProperty("items").EnumerateArray()
            .Select(item => item.GetProperty("name").GetString()!)
            .ToArray();
    }

    private async Task AddOfferingsAsync(params string[] names)
    {
        using var scope = factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var categoryId = await dbContext.Categories.OrderBy(c => c.Id).Select(c => c.Id).FirstAsync();
        dbContext.Offerings.AddRange(names.Select(name => new Offering { Name = name, CategoryId = categoryId }));
        await dbContext.SaveChangesAsync();
    }
}
