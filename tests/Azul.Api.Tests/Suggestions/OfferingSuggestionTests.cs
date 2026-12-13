using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Azul.Api.Data;
using Azul.Api.DTOs.Auth;
using Azul.Api.Entities;
using Azul.Api.Services.Suggestions;
using Azul.Api.Tests.Auth;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Azul.Api.Tests.Suggestions;

// Offering suggestions: the public notice, suggestions that come with a ficha, and what the admin does with them.
// The database is shared by every test, so each test uses its own unique texts and filters what it reads by them.
[Collection(ApiCollection.Name)]
public class OfferingSuggestionTests(AuthApiFactory factory)
{
    private const string SuggestionsUrl = "/api/offering-suggestions";
    private const string AdminSuggestionsUrl = "/api/admin/offering-suggestions";
    private const string MyProviderUrl = "/api/me/provider";
    private const int OfferingId = 1;

    // ---------- Normalization ----------

    [Theory]
    [InlineData("Plomería", "plomeria")]
    [InlineData("  Armado   de  PLACARES ", "armado de placares")]
    [InlineData("Cuidado de niños", "cuidado de ninos")]
    [InlineData("ÁÉÍÓÚ üñ", "aeiou un")]
    public void Normalize_lowercases_removes_diacritics_and_collapses_whitespace(string text, string expected)
    {
        Assert.Equal(expected, OfferingSuggestionText.Normalize(text));
    }

    // ---------- POST /api/offering-suggestions ----------

    [Fact]
    public async Task Public_suggestion_without_session_returns_204_and_is_stored_normalized()
    {
        var token = Token();
        var response = await factory.CreateClient().PostAsJsonAsync(SuggestionsUrl, new { text = $"  Plomería   {token} " });

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        var row = Assert.Single(await LoadSuggestionsAsync(token));
        Assert.Equal($"Plomería {token}", row.Text);
        Assert.Equal($"plomeria {token}", row.NormalizedText);
        Assert.Equal(OfferingSuggestionStatus.Pending, row.Status);
        Assert.Null(row.UserId);
        Assert.Null(row.ProviderId);
    }

    [Fact]
    public async Task Public_suggestion_with_session_links_the_user()
    {
        var token = Token();
        var client = await SignedInClientAsync();
        var me = await client.GetFromJsonAsync<MeDto>("/api/me");

        var response = await client.PostAsJsonAsync(SuggestionsUrl, new { text = $"cerrajeria {token}" });

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(me!.Id, Assert.Single(await LoadSuggestionsAsync(token)).UserId);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("ab")]
    [InlineData(" a  ")]
    public async Task Public_suggestion_with_a_short_text_returns_400(string text)
    {
        var response = await factory.CreateClient().PostAsJsonAsync(SuggestionsUrl, new { text });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("validation.failed", await ReadCodeAsync(response));
    }

    [Fact]
    public async Task Public_suggestion_with_a_long_text_returns_400_but_80_characters_are_fine()
    {
        var client = factory.CreateClient();

        var tooLong = await client.PostAsJsonAsync(SuggestionsUrl, new { text = new string('a', 81) });
        var maxLength = await client.PostAsJsonAsync(SuggestionsUrl, new { text = new string('b', 80) });

        Assert.Equal(HttpStatusCode.BadRequest, tooLong.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, maxLength.StatusCode);
    }

    // ---------- Suggestions that come with a ficha ----------

    [Fact]
    public async Task Create_ficha_with_only_suggestions_succeeds_and_my_ficha_returns_them_as_pending()
    {
        var token = Token();
        var client = await SignedInClientAsync();

        var response = await client.PostAsJsonAsync("/api/providers",
            ProviderBody(offeringIds: [], suggestedServices: [$"Plomería {token}", $"gasista {token}"]));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var mine = await client.GetFromJsonAsync<JsonElement>(MyProviderUrl);
        Assert.Equal(0, mine.GetProperty("offerings").GetArrayLength());
        Assert.Equal(
            [$"Plomería {token}", $"gasista {token}"],
            SuggestionTexts(mine, "Pending"));
        var rows = await LoadSuggestionsAsync(token);
        Assert.All(rows, r => Assert.NotNull(r.ProviderId));
        Assert.All(rows, r => Assert.NotNull(r.UserId));
    }

    [Fact]
    public async Task Create_ficha_with_offerings_and_suggestions_keeps_both()
    {
        var token = Token();
        var client = await SignedInClientAsync();

        var response = await client.PostAsJsonAsync("/api/providers",
            ProviderBody(offeringIds: [OfferingId], suggestedServices: [$"arreglo de toldos {token}"]));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var mine = await client.GetFromJsonAsync<JsonElement>(MyProviderUrl);
        Assert.Equal(1, mine.GetProperty("offerings").GetArrayLength());
        Assert.Single(SuggestionTexts(mine, "Pending"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Create_ficha_with_neither_offerings_nor_suggestions_returns_400(bool emptyArray)
    {
        var client = await SignedInClientAsync();

        var response = await client.PostAsJsonAsync("/api/providers",
            ProviderBody(offeringIds: [], suggestedServices: emptyArray ? [] : null));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("validation.failed", await ReadCodeAsync(response));
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(MyProviderUrl)).StatusCode);
    }

    [Fact]
    public async Task Create_ficha_with_blank_suggestions_and_no_offerings_returns_400()
    {
        var client = await SignedInClientAsync();

        var response = await client.PostAsJsonAsync("/api/providers",
            ProviderBody(offeringIds: [], suggestedServices: ["", "   "]));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Create_ficha_with_more_than_three_suggestions_returns_400()
    {
        var token = Token();
        var client = await SignedInClientAsync();

        var response = await client.PostAsJsonAsync("/api/providers", ProviderBody(
            offeringIds: [],
            suggestedServices: Enumerable.Range(1, 4).Select(i => $"servicio {i} {token}").ToArray()));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Empty(await LoadSuggestionsAsync(token));
    }

    [Fact]
    public async Task Create_ficha_with_three_suggestions_succeeds()
    {
        var token = Token();
        var client = await SignedInClientAsync();

        var response = await client.PostAsJsonAsync("/api/providers", ProviderBody(
            offeringIds: [],
            suggestedServices: Enumerable.Range(1, 3).Select(i => $"servicio {i} {token}").ToArray()));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal(3, (await LoadSuggestionsAsync(token)).Count);
    }

    [Theory]
    [InlineData("ab")]
    [InlineData("0123456789012345678901234567890123456789012345678901234567890123456789012345678901")]
    public async Task Create_ficha_with_a_suggestion_of_invalid_length_returns_400(string suggestion)
    {
        var client = await SignedInClientAsync();

        var response = await client.PostAsJsonAsync("/api/providers",
            ProviderBody(offeringIds: [OfferingId], suggestedServices: ["valid text", suggestion]));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Create_ficha_with_the_same_suggestion_twice_stores_it_once()
    {
        var token = Token();
        var client = await SignedInClientAsync();

        var response = await client.PostAsJsonAsync("/api/providers", ProviderBody(
            offeringIds: [], suggestedServices: [$"Plomería {token}", $"plomeria   {token}", $"PLOMERÍA {token}"]));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var row = Assert.Single(await LoadSuggestionsAsync(token));
        Assert.Equal($"Plomería {token}", row.Text);
    }

    [Fact]
    public async Task A_ficha_cannot_have_two_pending_suggestions_with_the_same_normalized_text()
    {
        var token = Token();
        var (_, providerId) = await ClientWithProviderAsync(suggestedServices: [$"plomeria {token}"]);

        // The unique index is the safety net for two requests arriving at once.
        await Assert.ThrowsAsync<DbUpdateException>(() => WithDbAsync(async db =>
        {
            db.OfferingSuggestions.Add(NewRow($"Plomería {token}", providerId));
            await db.SaveChangesAsync();
            return 0;
        }));
    }

    [Fact]
    public async Task Edit_replaces_the_pending_suggestions_and_keeps_the_resolved_ones()
    {
        var token = Token();
        var (client, providerId) = await ClientWithProviderAsync(
            suggestedServices: [$"alfa {token}", $"beta {token}"]);
        await AdminClient().PostAsJsonAsync($"{AdminSuggestionsUrl}/dismiss", new { normalizedText = $"alfa {token}" });

        var response = await client.PutAsJsonAsync(MyProviderUrl, ProviderBody(
            offeringIds: [OfferingId], suggestedServices: [$"beta {token}", $"gamma {token}"]));

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        var rows = (await LoadSuggestionsAsync(token)).Where(r => r.ProviderId == providerId).ToList();
        Assert.Equal(
            [$"beta {token}", $"gamma {token}"],
            rows.Where(r => r.Status == OfferingSuggestionStatus.Pending).Select(r => r.Text).Order().ToArray());
        Assert.Equal($"alfa {token}", Assert.Single(rows, r => r.Status == OfferingSuggestionStatus.Dismissed).Text);
        Assert.Equal(3, rows.Count);
        var mine = await client.GetFromJsonAsync<JsonElement>(MyProviderUrl);
        Assert.Equal(2, SuggestionTexts(mine, "Pending").Length);
        Assert.Equal([$"alfa {token}"], SuggestionTexts(mine, "Dismissed"));
    }

    [Fact]
    public async Task Edit_with_an_empty_array_clears_the_pending_suggestions_and_without_the_field_keeps_them()
    {
        var token = Token();
        var (client, _) = await ClientWithProviderAsync(suggestedServices: [$"alfa {token}"]);

        await client.PutAsJsonAsync(MyProviderUrl, ProviderBody(offeringIds: [OfferingId], suggestedServices: null));
        Assert.Single(await LoadSuggestionsAsync(token));

        var response = await client.PutAsJsonAsync(MyProviderUrl, ProviderBody(offeringIds: [OfferingId], suggestedServices: []));

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Empty(await LoadSuggestionsAsync(token));
    }

    [Fact]
    public async Task Edit_with_neither_offerings_nor_suggestions_returns_400_and_changes_nothing()
    {
        var token = Token();
        var (client, _) = await ClientWithProviderAsync(suggestedServices: [$"alfa {token}"]);

        var response = await client.PutAsJsonAsync(MyProviderUrl, ProviderBody(offeringIds: [], suggestedServices: []));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Single(await LoadSuggestionsAsync(token));
    }

    [Fact]
    public async Task Edit_of_a_published_ficha_cannot_swap_all_its_services_for_suggestions()
    {
        var token = Token();
        var (client, providerId) = await ClientWithProviderAsync();
        var publish = await AdminClient().PostAsync($"/api/admin/providers/{providerId}/publish", null);
        publish.EnsureSuccessStatusCode();

        var response = await client.PutAsJsonAsync(
            MyProviderUrl, ProviderBody(offeringIds: [], suggestedServices: [$"alfa {token}"]));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal([OfferingId], await ProviderOfferingIdsAsync(providerId));
        Assert.Empty(await LoadSuggestionsAsync(token));
    }

    [Fact]
    public async Task Edit_of_a_published_ficha_can_add_suggestions_while_keeping_a_service()
    {
        var token = Token();
        var (client, providerId) = await ClientWithProviderAsync();
        (await AdminClient().PostAsync($"/api/admin/providers/{providerId}/publish", null)).EnsureSuccessStatusCode();

        var response = await client.PutAsJsonAsync(
            MyProviderUrl, ProviderBody(offeringIds: [OfferingId], suggestedServices: [$"alfa {token}"]));

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Single(await LoadSuggestionsAsync(token));
        Assert.Equal(ProviderStatus.Published, await StatusOfAsync(providerId));
    }

    [Fact]
    public async Task Admin_edit_of_a_ficha_accepts_suggestions_and_the_admin_detail_returns_them()
    {
        var token = Token();
        var (_, providerId) = await ClientWithProviderAsync();
        var admin = AdminClient();

        var response = await admin.PutAsJsonAsync($"/api/admin/providers/{providerId}", ProviderBody(
            offeringIds: [], suggestedServices: [$"alfa {token}"]));

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        var detail = await admin.GetFromJsonAsync<JsonElement>($"/api/admin/providers/{providerId}");
        Assert.Equal(
            [$"alfa {token}"],
            detail.GetProperty("pendingSuggestions").EnumerateArray().Select(e => e.GetString()!).ToArray());
    }

    [Fact]
    public async Task My_ficha_without_suggestions_returns_an_empty_list()
    {
        var (client, _) = await ClientWithProviderAsync();

        var mine = await client.GetFromJsonAsync<JsonElement>(MyProviderUrl);

        Assert.Equal(0, mine.GetProperty("suggestions").GetArrayLength());
    }

    [Fact]
    public async Task My_ficha_lists_each_suggestion_with_its_status_in_creation_order()
    {
        var token = Token();
        var (client, _) = await ClientWithProviderAsync(suggestedServices: [$"alfa {token}", $"beta {token}"]);
        await AdminClient().PostAsJsonAsync($"{AdminSuggestionsUrl}/dismiss", new { normalizedText = $"alfa {token}" });

        var mine = await client.GetFromJsonAsync<JsonElement>(MyProviderUrl);

        var suggestions = mine.GetProperty("suggestions").EnumerateArray().ToList();
        Assert.Equal([$"alfa {token}", $"beta {token}"], suggestions.Select(s => s.GetProperty("text").GetString()!).ToArray());
        Assert.Equal(["Dismissed", "Pending"], suggestions.Select(s => s.GetProperty("status").GetString()!).ToArray());
        Assert.All(suggestions, s => Assert.Equal(JsonValueKind.Null, s.GetProperty("offeringName").ValueKind));
    }

    [Fact]
    public async Task My_ficha_hides_a_dismissed_suggestion_while_the_same_text_is_suggested_again()
    {
        var token = Token();
        var (client, _) = await ClientWithProviderAsync(suggestedServices: [$"alfa {token}"]);
        await AdminClient().PostAsJsonAsync($"{AdminSuggestionsUrl}/dismiss", new { normalizedText = $"alfa {token}" });
        await client.PutAsJsonAsync(MyProviderUrl, ProviderBody(offeringIds: [OfferingId], suggestedServices: [$"Alfa {token}"]));

        var mine = await client.GetFromJsonAsync<JsonElement>(MyProviderUrl);

        var suggestion = Assert.Single(mine.GetProperty("suggestions").EnumerateArray());
        Assert.Equal("Pending", suggestion.GetProperty("status").GetString());
    }

    [Fact]
    public async Task An_assigned_suggestion_shows_on_my_ficha_with_the_offering_name()
    {
        var token = Token();
        var offeringId = await CreateOfferingInNewCategoryAsync(token);
        var (client, _) = await ClientWithProviderAsync(suggestedServices: [$"alfa {token}"]);

        (await AdminClient().PostAsJsonAsync($"{AdminSuggestionsUrl}/assign",
            new { normalizedText = $"alfa {token}", offeringId, addAsKeyword = false })).EnsureSuccessStatusCode();

        var mine = await client.GetFromJsonAsync<JsonElement>(MyProviderUrl);
        var suggestion = Assert.Single(mine.GetProperty("suggestions").EnumerateArray());
        Assert.Equal("Assigned", suggestion.GetProperty("status").GetString());
        Assert.Equal($"Offering {token}", suggestion.GetProperty("offeringName").GetString());
    }

    [Fact]
    public async Task Suggestions_resolved_more_than_thirty_days_ago_are_not_shown_on_my_ficha()
    {
        var token = Token();
        var (client, providerId) = await ClientWithProviderAsync(
            offeringIds: [OfferingId], suggestedServices: [$"alfa {token}", $"beta {token}"]);
        await AdminClient().PostAsJsonAsync($"{AdminSuggestionsUrl}/dismiss", new { normalizedText = $"alfa {token}" });
        await AdminClient().PostAsJsonAsync($"{AdminSuggestionsUrl}/dismiss", new { normalizedText = $"beta {token}" });
        await WithDbAsync(db => db.OfferingSuggestions
            .Where(s => s.ProviderId == providerId && s.NormalizedText == $"alfa {token}")
            .ExecuteUpdateAsync(u => u.SetProperty(s => s.ResolvedAt, DateTime.UtcNow.AddDays(-31))));

        var mine = await client.GetFromJsonAsync<JsonElement>(MyProviderUrl);

        Assert.Equal([$"beta {token}"], SuggestionTexts(mine, "Dismissed"));
    }

    [Fact]
    public async Task Deleting_a_ficha_removes_its_pending_suggestions_and_keeps_the_resolved_ones()
    {
        var token = Token();
        var (client, _) = await ClientWithProviderAsync(suggestedServices: [$"alfa {token}", $"beta {token}"]);
        await AdminClient().PostAsJsonAsync($"{AdminSuggestionsUrl}/dismiss", new { normalizedText = $"alfa {token}" });

        var response = await client.DeleteAsync(MyProviderUrl);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        var row = Assert.Single(await LoadSuggestionsAsync(token));
        Assert.Equal(OfferingSuggestionStatus.Dismissed, row.Status);
        Assert.Null(row.ProviderId);
    }

    [Fact]
    public async Task A_dismissed_suggestion_shows_on_my_ficha_while_it_has_no_services()
    {
        var token = Token();
        var (client, _) = await ClientWithProviderAsync(suggestedServices: [$"Alfa {token}"]);

        await AdminClient().PostAsJsonAsync($"{AdminSuggestionsUrl}/dismiss", new { normalizedText = $"alfa {token}" });

        var mine = await client.GetFromJsonAsync<JsonElement>(MyProviderUrl);
        Assert.Empty(SuggestionTexts(mine, "Pending"));
        Assert.Equal([$"Alfa {token}"], SuggestionTexts(mine, "Dismissed"));
    }

    [Fact]
    public async Task A_dismissed_suggestion_also_shows_when_the_ficha_has_a_service()
    {
        var token = Token();
        var (client, _) = await ClientWithProviderAsync(offeringIds: [OfferingId], suggestedServices: [$"alfa {token}"]);

        await AdminClient().PostAsJsonAsync($"{AdminSuggestionsUrl}/dismiss", new { normalizedText = $"alfa {token}" });

        var mine = await client.GetFromJsonAsync<JsonElement>(MyProviderUrl);
        Assert.Equal([$"alfa {token}"], SuggestionTexts(mine, "Dismissed"));
    }

    // ---------- A suggestion that is exactly a catalog service ----------

    [Fact]
    public async Task Create_with_a_suggestion_equal_to_an_offering_name_adds_the_offering_instead()
    {
        var token = Token();
        var offeringId = await CreateOfferingInNewCategoryAsync(token);
        var client = await SignedInClientAsync();

        // Same name, different capitals.
        var response = await client.PostAsJsonAsync("/api/providers",
            ProviderBody(offeringIds: [], suggestedServices: [$"OFFERING {token}"]));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var providerId = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();
        Assert.Equal([offeringId], await ProviderOfferingIdsAsync(providerId));
        Assert.Empty(await LoadSuggestionsAsync(token));
    }

    [Fact]
    public async Task Create_with_a_suggestion_equal_to_a_keyword_adds_the_offering_and_keeps_the_other_suggestions()
    {
        var token = Token();
        var offeringId = await CreateOfferingInNewCategoryAsync(token, keywords: [$"afilador {token}"]);
        var client = await SignedInClientAsync();

        var response = await client.PostAsJsonAsync("/api/providers", ProviderBody(
            offeringIds: [OfferingId], suggestedServices: [$"Afilador {token}", $"otra cosa {token}"]));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var providerId = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();
        Assert.Equal(new[] { OfferingId, offeringId }.Order().ToArray(), (await ProviderOfferingIdsAsync(providerId)).ToArray());
        Assert.Equal($"otra cosa {token}", Assert.Single(await LoadSuggestionsAsync(token)).Text);
    }

    [Fact]
    public async Task A_suggestion_equal_to_an_offering_already_chosen_does_not_duplicate_it()
    {
        var token = Token();
        var offeringId = await CreateOfferingInNewCategoryAsync(token);
        var client = await SignedInClientAsync();

        var response = await client.PostAsJsonAsync("/api/providers",
            ProviderBody(offeringIds: [offeringId], suggestedServices: [$"offering {token}"]));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var providerId = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();
        Assert.Equal([offeringId], await ProviderOfferingIdsAsync(providerId));
        Assert.Empty(await LoadSuggestionsAsync(token));
    }

    [Fact]
    public async Task Edit_with_a_suggestion_equal_to_a_keyword_adds_the_offering()
    {
        var token = Token();
        var offeringId = await CreateOfferingInNewCategoryAsync(token, keywords: [$"afilador {token}"]);
        var (client, providerId) = await ClientWithProviderAsync();

        var response = await client.PutAsJsonAsync(MyProviderUrl,
            ProviderBody(offeringIds: [OfferingId], suggestedServices: [$"afilador {token}"]));

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(new[] { OfferingId, offeringId }.Order().ToArray(), (await ProviderOfferingIdsAsync(providerId)).ToArray());
        Assert.Empty(await LoadSuggestionsAsync(token));
    }

    [Fact]
    public async Task Edit_of_a_published_ficha_can_drop_its_services_if_a_suggestion_is_exactly_a_catalog_service()
    {
        var token = Token();
        var offeringId = await CreateOfferingInNewCategoryAsync(token);
        var (client, providerId) = await ClientWithProviderAsync();
        (await AdminClient().PostAsync($"/api/admin/providers/{providerId}/publish", null)).EnsureSuccessStatusCode();

        var response = await client.PutAsJsonAsync(MyProviderUrl,
            ProviderBody(offeringIds: [], suggestedServices: [$"offering {token}"]));

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal([offeringId], await ProviderOfferingIdsAsync(providerId));
        Assert.Equal(ProviderStatus.Published, await StatusOfAsync(providerId));
        Assert.Empty(await LoadSuggestionsAsync(token));
    }

    [Fact]
    public async Task Admin_list_tells_which_fichas_have_no_service()
    {
        var token = Token();
        var (_, withService) = await ClientWithProviderAsync(offeringIds: [OfferingId], suggestedServices: [$"alfa {token}"]);
        var (_, withoutService) = await ClientWithProviderAsync(suggestedServices: [$"alfa {token}"]);

        var group = Assert.Single(await GetGroupsAsync(token));

        var providers = group.GetProperty("providers").EnumerateArray().ToDictionary(
            p => p.GetProperty("id").GetInt32(), p => p.GetProperty("hasOfferings").GetBoolean());
        Assert.True(providers[withService]);
        Assert.False(providers[withoutService]);
    }

    // ---------- GET /api/admin/offering-suggestions ----------

    [Fact]
    public async Task Admin_list_requires_the_admin_role()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await factory.CreateClient().GetAsync(AdminSuggestionsUrl)).StatusCode);
        var user = await SignedInClientAsync();
        Assert.Equal(HttpStatusCode.Forbidden, (await user.GetAsync(AdminSuggestionsUrl)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await user.PostAsJsonAsync($"{AdminSuggestionsUrl}/dismiss", new { normalizedText = "x" })).StatusCode);
    }

    [Fact]
    public async Task Admin_list_groups_by_normalized_text_with_counts_providers_and_most_frequent_text()
    {
        var token = Token();
        var (_, firstId) = await ClientWithProviderAsync(suggestedServices: [$"Plomería {token}"]);
        var (_, secondId) = await ClientWithProviderAsync(suggestedServices: [$"plomeria {token}"]);
        await ClientWithProviderAsync(suggestedServices: [$"plomeria  {token}"]);
        await factory.CreateClient().PostAsJsonAsync(SuggestionsUrl, new { text = $"PLOMERIA {token}" });
        await factory.CreateClient().PostAsJsonAsync(SuggestionsUrl, new { text = $"cerrajeria {token}" });

        var groups = await GetGroupsAsync(token);

        Assert.Equal(2, groups.Count);
        var plumbing = groups[0];
        Assert.Equal($"plomeria {token}", plumbing.GetProperty("normalizedText").GetString());
        Assert.Equal(4, plumbing.GetProperty("count").GetInt32());
        // "plomeria {token}" was written twice (the second ficha and, with a collapsed space, the third).
        Assert.Equal($"plomeria {token}", plumbing.GetProperty("text").GetString());
        var providerIds = plumbing.GetProperty("providers").EnumerateArray().Select(p => p.GetProperty("id").GetInt32()).ToList();
        Assert.Equal(3, providerIds.Count);
        Assert.Contains(firstId, providerIds);
        Assert.Contains(secondId, providerIds);
        Assert.Equal("Ana Test", plumbing.GetProperty("providers")[0].GetProperty("displayName").GetString());
        Assert.Equal($"cerrajeria {token}", groups[1].GetProperty("normalizedText").GetString());
        Assert.Equal(1, groups[1].GetProperty("count").GetInt32());
        Assert.Empty(groups[1].GetProperty("providers").EnumerateArray());
    }

    [Fact]
    public async Task Admin_list_only_returns_pending_suggestions()
    {
        var token = Token();
        await factory.CreateClient().PostAsJsonAsync(SuggestionsUrl, new { text = $"alfa {token}" });
        await factory.CreateClient().PostAsJsonAsync(SuggestionsUrl, new { text = $"beta {token}" });
        await AdminClient().PostAsJsonAsync($"{AdminSuggestionsUrl}/dismiss", new { normalizedText = $"alfa {token}" });

        var groups = await GetGroupsAsync(token);

        Assert.Equal($"beta {token}", Assert.Single(groups).GetProperty("normalizedText").GetString());
    }

    [Fact]
    public async Task Admin_list_orders_by_count_descending()
    {
        var token = Token();
        await factory.CreateClient().PostAsJsonAsync(SuggestionsUrl, new { text = $"aaa {token}" });
        foreach (var _ in Enumerable.Range(0, 3))
        {
            await factory.CreateClient().PostAsJsonAsync(SuggestionsUrl, new { text = $"zzz {token}" });
        }

        var groups = await GetGroupsAsync(token);

        Assert.Equal([$"zzz {token}", $"aaa {token}"], groups.Select(g => g.GetProperty("normalizedText").GetString()!).ToArray());
    }

    [Fact]
    public async Task Admin_list_shows_similar_offerings_by_name_keyword_and_trigram_similarity()
    {
        var token = Token();
        var categoryId = await CreateCategoryAsync($"Home {token}");
        var byName = await CreateOfferingAsync(categoryId, "Gasista matriculado");
        var byKeyword = await CreateOfferingAsync(categoryId, "Instalaciones", ["Gasista de zona"]);
        var byTrigram = await CreateOfferingAsync(categoryId, "Gasistas");
        var unrelated = await CreateOfferingAsync(categoryId, "Peluqueria");
        await factory.CreateClient().PostAsJsonAsync(SuggestionsUrl, new { text = "Gasista" });

        var group = Assert.Single(await GetGroupsAsync("gasista"), g => g.GetProperty("normalizedText").GetString() == "gasista");

        var similar = group.GetProperty("similarOfferings").EnumerateArray().ToList();
        var ids = similar.Select(o => o.GetProperty("id").GetInt32()).ToList();
        // By name, by keyword and by pg_trgm similarity.
        Assert.Contains(byName, ids);
        Assert.Contains(byKeyword, ids);
        Assert.Contains(byTrigram, ids);
        Assert.DoesNotContain(unrelated, ids);
        Assert.True(similar.Count <= 5);
        Assert.Equal($"Home {token}", similar.Single(o => o.GetProperty("id").GetInt32() == byName).GetProperty("categoryName").GetString());
    }

    [Fact]
    public async Task Admin_list_similar_offerings_are_limited_to_five()
    {
        var token = Token();
        var categoryId = await CreateCategoryAsync($"Many {token}");
        foreach (var i in Enumerable.Range(1, 7))
        {
            await CreateOfferingAsync(categoryId, $"Carpintero {i} {token}");
        }
        await factory.CreateClient().PostAsJsonAsync(SuggestionsUrl, new { text = $"carpintero {token}" });

        var group = Assert.Single(await GetGroupsAsync(token));

        Assert.Equal(5, group.GetProperty("similarOfferings").GetArrayLength());
    }

    [Fact]
    public async Task Admin_list_finds_a_similar_offering_without_the_diacritics_the_phone_did_not_send()
    {
        var token = Token();
        var categoryId = await CreateCategoryAsync($"Cat {token}");
        var offering = await CreateOfferingAsync(categoryId, $"Plomería {token}");
        await factory.CreateClient().PostAsJsonAsync(SuggestionsUrl, new { text = $"plomeria {token}" });

        var group = Assert.Single(await GetGroupsAsync(token));

        Assert.Equal(offering, group.GetProperty("similarOfferings")[0].GetProperty("id").GetInt32());
    }

    // ---------- POST assign ----------

    [Fact]
    public async Task Assign_adds_the_offering_to_every_ficha_of_the_group_and_marks_all_rows_assigned()
    {
        var token = Token();
        var offeringId = await CreateOfferingInNewCategoryAsync(token);
        var (_, firstId) = await ClientWithProviderAsync(suggestedServices: [$"Plomería {token}"]);
        var (_, secondId) = await ClientWithProviderAsync(suggestedServices: [$"plomeria {token}"]);
        await factory.CreateClient().PostAsJsonAsync(SuggestionsUrl, new { text = $"plomeria {token}" });
        await ClientWithProviderAsync(suggestedServices: [$"otro {token}"]);

        var response = await AdminClient().PostAsJsonAsync($"{AdminSuggestionsUrl}/assign",
            new { normalizedText = $"plomeria {token}", offeringId, addAsKeyword = false });

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal([firstId, secondId], await ProviderIdsOfferingAsync(offeringId));
        var rows = await LoadSuggestionsAsync(token);
        var assigned = rows.Where(r => r.NormalizedText == $"plomeria {token}").ToList();
        Assert.Equal(3, assigned.Count);
        Assert.All(assigned, r =>
        {
            Assert.Equal(OfferingSuggestionStatus.Assigned, r.Status);
            Assert.Equal(offeringId, r.OfferingId);
            Assert.NotNull(r.ResolvedAt);
        });
        Assert.Equal(OfferingSuggestionStatus.Pending, Assert.Single(rows, r => r.NormalizedText == $"otro {token}").Status);
        Assert.Equal($"otro {token}", Assert.Single(await GetGroupsAsync(token)).GetProperty("normalizedText").GetString());
        Assert.Empty((await LoadOfferingAsync(offeringId)).Keywords);
    }

    [Fact]
    public async Task Assign_with_keyword_adds_the_normalized_text_as_a_keyword_once()
    {
        var token = Token();
        var offeringId = await CreateOfferingInNewCategoryAsync(token, ["Existing"]);
        await factory.CreateClient().PostAsJsonAsync(SuggestionsUrl, new { text = $"  Plomería   {token}" });
        await factory.CreateClient().PostAsJsonAsync(SuggestionsUrl, new { text = $"otro {token}" });
        var admin = AdminClient();

        var first = await admin.PostAsJsonAsync($"{AdminSuggestionsUrl}/assign",
            new { normalizedText = $"plomeria {token}", offeringId, addAsKeyword = true });
        // The same text suggested again later: assigning it again must not duplicate the keyword.
        await factory.CreateClient().PostAsJsonAsync(SuggestionsUrl, new { text = $"PLOMERIA {token}" });
        var second = await admin.PostAsJsonAsync($"{AdminSuggestionsUrl}/assign",
            new { normalizedText = $"plomeria {token}", offeringId, addAsKeyword = true });

        Assert.Equal(HttpStatusCode.NoContent, first.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, second.StatusCode);
        Assert.Equal(["Existing", $"plomeria {token}"], (await LoadOfferingAsync(offeringId)).Keywords);
    }

    [Fact]
    public async Task Assign_leaves_alone_the_fichas_that_already_offer_the_service()
    {
        var token = Token();
        var offeringId = await CreateOfferingInNewCategoryAsync(token);
        var (client, providerId) = await ClientWithProviderAsync(suggestedServices: [$"alfa {token}"]);
        await client.PutAsJsonAsync(MyProviderUrl, ProviderBody(offeringIds: [offeringId], suggestedServices: [$"alfa {token}"]));

        var response = await AdminClient().PostAsJsonAsync($"{AdminSuggestionsUrl}/assign",
            new { normalizedText = $"alfa {token}", offeringId, addAsKeyword = false });

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal([providerId], await ProviderIdsOfferingAsync(offeringId));
    }

    [Fact]
    public async Task Assign_with_a_text_too_long_for_a_keyword_returns_400_and_changes_nothing()
    {
        var token = Token();
        var offeringId = await CreateOfferingInNewCategoryAsync(token);
        var longText = $"{new string('x', 40)} {token}";
        await factory.CreateClient().PostAsJsonAsync(SuggestionsUrl, new { text = longText });

        var response = await AdminClient().PostAsJsonAsync($"{AdminSuggestionsUrl}/assign",
            new { normalizedText = longText, offeringId, addAsKeyword = true });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(OfferingSuggestionStatus.Pending, Assert.Single(await LoadSuggestionsAsync(token)).Status);
    }

    [Fact]
    public async Task Assign_unknown_text_returns_404_suggestion_not_found()
    {
        var offeringId = await CreateOfferingInNewCategoryAsync(Token());

        var response = await AdminClient().PostAsJsonAsync($"{AdminSuggestionsUrl}/assign",
            new { normalizedText = $"nope {Token()}", offeringId, addAsKeyword = false });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("suggestion_not_found", await ReadCodeAsync(response));
    }

    [Fact]
    public async Task Assign_unknown_offering_returns_404_offering_not_found()
    {
        var token = Token();
        await factory.CreateClient().PostAsJsonAsync(SuggestionsUrl, new { text = $"alfa {token}" });

        var response = await AdminClient().PostAsJsonAsync($"{AdminSuggestionsUrl}/assign",
            new { normalizedText = $"alfa {token}", offeringId = 999_999, addAsKeyword = false });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("offering_not_found", await ReadCodeAsync(response));
        Assert.Equal(OfferingSuggestionStatus.Pending, Assert.Single(await LoadSuggestionsAsync(token)).Status);
    }

    [Fact]
    public async Task Assign_without_offering_id_returns_400()
    {
        var response = await AdminClient().PostAsJsonAsync($"{AdminSuggestionsUrl}/assign",
            new { normalizedText = "alfa" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("validation.failed", await ReadCodeAsync(response));
    }

    [Fact]
    public async Task Assign_an_already_resolved_text_returns_404()
    {
        var token = Token();
        var offeringId = await CreateOfferingInNewCategoryAsync(token);
        await factory.CreateClient().PostAsJsonAsync(SuggestionsUrl, new { text = $"alfa {token}" });
        var admin = AdminClient();
        var body = new { normalizedText = $"alfa {token}", offeringId, addAsKeyword = false };
        await admin.PostAsJsonAsync($"{AdminSuggestionsUrl}/assign", body);

        var again = await admin.PostAsJsonAsync($"{AdminSuggestionsUrl}/assign", body);

        Assert.Equal(HttpStatusCode.NotFound, again.StatusCode);
        Assert.Equal("suggestion_not_found", await ReadCodeAsync(again));
    }

    // ---------- POST dismiss ----------

    [Fact]
    public async Task Dismiss_marks_every_row_of_the_group_dismissed_and_removes_it_from_the_list()
    {
        var token = Token();
        await ClientWithProviderAsync(suggestedServices: [$"Alfa {token}"]);
        await factory.CreateClient().PostAsJsonAsync(SuggestionsUrl, new { text = $"alfa {token}" });
        var admin = AdminClient();

        var response = await admin.PostAsJsonAsync($"{AdminSuggestionsUrl}/dismiss", new { normalizedText = $"alfa {token}" });

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        var rows = await LoadSuggestionsAsync(token);
        Assert.Equal(2, rows.Count);
        Assert.All(rows, r =>
        {
            Assert.Equal(OfferingSuggestionStatus.Dismissed, r.Status);
            Assert.NotNull(r.ResolvedAt);
            Assert.Null(r.OfferingId);
        });
        Assert.Empty(await GetGroupsAsync(token));

        var again = await admin.PostAsJsonAsync($"{AdminSuggestionsUrl}/dismiss", new { normalizedText = $"alfa {token}" });
        Assert.Equal(HttpStatusCode.NotFound, again.StatusCode);
        Assert.Equal("suggestion_not_found", await ReadCodeAsync(again));
    }

    [Fact]
    public async Task Dismiss_without_text_returns_400()
    {
        var response = await AdminClient().PostAsJsonAsync($"{AdminSuggestionsUrl}/dismiss", new { normalizedText = "" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    // ---------- Publish ----------

    [Fact]
    public async Task Publish_is_blocked_while_the_ficha_has_pending_suggestions_and_allowed_after_assigning()
    {
        var token = Token();
        var offeringId = await CreateOfferingInNewCategoryAsync(token);
        var (_, providerId) = await ClientWithProviderAsync(
            offeringIds: [OfferingId], suggestedServices: [$"alfa {token}"]);
        var admin = AdminClient();

        var blocked = await admin.PostAsync($"/api/admin/providers/{providerId}/publish", null);

        Assert.Equal(HttpStatusCode.Conflict, blocked.StatusCode);
        Assert.Equal("unresolved_suggestions", await ReadCodeAsync(blocked));
        Assert.Equal(ProviderStatus.Pending, await StatusOfAsync(providerId));

        await admin.PostAsJsonAsync($"{AdminSuggestionsUrl}/assign",
            new { normalizedText = $"alfa {token}", offeringId, addAsKeyword = false });
        var allowed = await admin.PostAsync($"/api/admin/providers/{providerId}/publish", null);

        Assert.Equal(HttpStatusCode.NoContent, allowed.StatusCode);
        Assert.Equal(ProviderStatus.Published, await StatusOfAsync(providerId));
    }

    [Fact]
    public async Task Publish_is_allowed_after_dismissing_when_the_ficha_has_other_services()
    {
        var token = Token();
        var (_, providerId) = await ClientWithProviderAsync(
            offeringIds: [OfferingId], suggestedServices: [$"alfa {token}"]);
        var admin = AdminClient();
        await admin.PostAsJsonAsync($"{AdminSuggestionsUrl}/dismiss", new { normalizedText = $"alfa {token}" });

        var response = await admin.PostAsync($"/api/admin/providers/{providerId}/publish", null);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    [Fact]
    public async Task Publish_is_blocked_when_the_ficha_is_left_with_no_services_after_dismissing_its_only_suggestion()
    {
        var token = Token();
        var (_, providerId) = await ClientWithProviderAsync(offeringIds: [], suggestedServices: [$"alfa {token}"]);
        var admin = AdminClient();
        await admin.PostAsJsonAsync($"{AdminSuggestionsUrl}/dismiss", new { normalizedText = $"alfa {token}" });

        var response = await admin.PostAsync($"/api/admin/providers/{providerId}/publish", null);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("no_offerings", await ReadCodeAsync(response));
    }

    [Fact]
    public async Task Publish_of_a_ficha_without_suggestions_still_works()
    {
        var (_, providerId) = await ClientWithProviderAsync();

        var response = await AdminClient().PostAsync($"/api/admin/providers/{providerId}/publish", null);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    // ---------- Helpers ----------

    // A unique lowercase token, so each test finds only its own rows in the shared database.
    private static string Token() => Guid.NewGuid().ToString("N")[..16];

    // Texts of the suggestions on "Mi ficha" with the given status ("Pending", "Assigned" or "Dismissed").
    private static string[] SuggestionTexts(JsonElement mine, string status)
        => mine.GetProperty("suggestions").EnumerateArray()
            .Where(s => s.GetProperty("status").GetString() == status)
            .Select(s => s.GetProperty("text").GetString()!)
            .ToArray();

    private async Task<HttpClient> SignedInClientAsync(string? subject = null)
    {
        var client = factory.CreateClient();
        var token = FakeGoogleTokenValidator.TokenFor(subject ?? Guid.NewGuid().ToString("N"));
        (await client.PostAsJsonAsync("/api/auth/google", new GoogleSignInDto(token))).EnsureSuccessStatusCode();
        return client;
    }

    private HttpClient? adminClient;

    // Signed in as the bootstrap admin (see AuthApiFactory).
    private HttpClient AdminClient()
    {
        if (adminClient is null)
        {
            adminClient = SignedInClientAsync("admin").GetAwaiter().GetResult();
        }

        return adminClient;
    }

    private async Task<(HttpClient Client, int ProviderId)> ClientWithProviderAsync(
        int[]? offeringIds = null, string[]? suggestedServices = null)
    {
        var client = await SignedInClientAsync();
        var response = await client.PostAsJsonAsync("/api/providers", ProviderBody(
            offeringIds: offeringIds ?? (suggestedServices is null ? [OfferingId] : []),
            suggestedServices: suggestedServices));
        response.EnsureSuccessStatusCode();
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return (client, json.RootElement.GetProperty("id").GetInt32());
    }

    // A different phone each time: there is a cap on fichas per number.
    private static string RandomPhone() => $"+549228{Random.Shared.Next(1_000_000, 9_999_999)}";

    private static object ProviderBody(int[] offeringIds, string[]? suggestedServices) => new
    {
        type = "Individual",
        firstName = "Ana",
        lastName = "Test",
        phoneNumber = RandomPhone(),
        offeringIds,
        suggestedServices,
        acceptedTerms = true
    };

    private async Task<List<JsonElement>> GetGroupsAsync(string textContains)
    {
        var all = await AdminClient().GetFromJsonAsync<JsonElement>(AdminSuggestionsUrl);
        return all.EnumerateArray()
            .Where(g => g.GetProperty("normalizedText").GetString()!.Contains(textContains))
            .ToList();
    }

    private async Task<int> CreateCategoryAsync(string name)
    {
        var response = await AdminClient().PostAsJsonAsync("/api/admin/categories", new { name });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();
    }

    private async Task<int> CreateOfferingAsync(int categoryId, string name, string[]? keywords = null)
    {
        var response = await AdminClient().PostAsJsonAsync("/api/admin/offerings", new { name, categoryId, keywords });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();
    }

    private async Task<int> CreateOfferingInNewCategoryAsync(string token, string[]? keywords = null)
    {
        var categoryId = await CreateCategoryAsync($"Category {token}");
        return await CreateOfferingAsync(categoryId, $"Offering {token}", keywords);
    }

    private static OfferingSuggestion NewRow(string text, int providerId) => new()
    {
        Text = text,
        NormalizedText = OfferingSuggestionText.Normalize(text),
        ProviderId = providerId,
        Status = OfferingSuggestionStatus.Pending,
        CreatedAt = DateTime.UtcNow
    };

    private Task<List<OfferingSuggestion>> LoadSuggestionsAsync(string token)
        => WithDbAsync(db => db.OfferingSuggestions.AsNoTracking()
            .Where(s => s.NormalizedText.Contains(token))
            .OrderBy(s => s.Id)
            .ToListAsync());

    private Task<Offering> LoadOfferingAsync(int offeringId)
        => WithDbAsync(db => db.Offerings.AsNoTracking().SingleAsync(o => o.Id == offeringId));

    private Task<List<int>> ProviderIdsOfferingAsync(int offeringId)
        => WithDbAsync(db => db.ProviderOfferings
            .Where(po => po.OfferingId == offeringId)
            .Select(po => po.ProviderId)
            .OrderBy(id => id)
            .ToListAsync());

    private Task<List<int>> ProviderOfferingIdsAsync(int providerId)
        => WithDbAsync(db => db.ProviderOfferings.Where(po => po.ProviderId == providerId)
            .Select(po => po.OfferingId).OrderBy(id => id).ToListAsync());

    private Task<ProviderStatus> StatusOfAsync(int providerId)
        => WithDbAsync(db => db.Providers.Where(p => p.Id == providerId).Select(p => p.Status).SingleAsync());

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
