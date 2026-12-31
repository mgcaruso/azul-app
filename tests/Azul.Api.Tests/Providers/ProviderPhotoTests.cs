using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Azul.Api.Data;
using Azul.Api.DTOs.Auth;
using Azul.Api.Entities;
using Azul.Api.Services.Images;
using Azul.Api.Tests.Auth;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SkiaSharp;

namespace Azul.Api.Tests.Providers;

// PUT and DELETE /api/me/provider/photo, the "Editada" mark and the admin photo actions.
[Collection(ApiCollection.Name)]
public class ProviderPhotoTests(AuthApiFactory factory)
{
    private const string MyPhotoUrl = "/api/me/provider/photo";
    private const string MyProviderUrl = "/api/me/provider";

    // ---------- Upload ----------

    [Fact]
    public async Task Upload_without_session_returns_401()
    {
        var response = await factory.CreateClient().PutAsync(MyPhotoUrl, PhotoForm(ImageBytes(SKEncodedImageFormat.Jpeg)));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Upload_without_a_ficha_returns_404()
    {
        var client = await SignedInClientAsync();

        var response = await client.PutAsync(MyPhotoUrl, PhotoForm(ImageBytes(SKEncodedImageFormat.Jpeg)));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Theory]
    [InlineData(SKEncodedImageFormat.Jpeg)]
    [InlineData(SKEncodedImageFormat.Png)]
    [InlineData(SKEncodedImageFormat.Webp)]
    public async Task Upload_saves_a_512_px_square_webp_and_the_ficha_returns_its_url(SKEncodedImageFormat format)
    {
        var (client, providerId) = await ClientWithProviderAsync();

        var response = await client.PutAsync(MyPhotoUrl, PhotoForm(ImageBytes(format, 1200, 800)));

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        var key = (await LoadProviderAsync(providerId)).PhotoKey;
        Assert.Matches($"^providers/{providerId}/[0-9a-f]{{32}}\\.webp$", key);
        // The ficha is where the photo URL comes from.
        var mine = await client.GetFromJsonAsync<JsonElement>(MyProviderUrl);
        Assert.EndsWith(key, mine.GetProperty("photoUrl").GetString());

        using var codec = SKCodec.Create(new MemoryStream(factory.ImageStorage.Files[key!]));
        Assert.Equal(SKEncodedImageFormat.Webp, codec.EncodedFormat);
        Assert.Equal(512, codec.Info.Width);
        Assert.Equal(512, codec.Info.Height);
    }

    [Fact]
    public async Task A_new_upload_uses_a_new_key_and_moves_the_old_file_to_deleted()
    {
        var (client, providerId) = await ClientWithProviderAsync();
        await client.PutAsync(MyPhotoUrl, PhotoForm(ImageBytes(SKEncodedImageFormat.Jpeg)));
        var firstKey = (await LoadProviderAsync(providerId)).PhotoKey!;

        await client.PutAsync(MyPhotoUrl, PhotoForm(ImageBytes(SKEncodedImageFormat.Png)));

        var secondKey = (await LoadProviderAsync(providerId)).PhotoKey!;
        Assert.NotEqual(firstKey, secondKey);
        Assert.False(factory.ImageStorage.Files.ContainsKey(firstKey));
        Assert.True(factory.ImageStorage.Files.ContainsKey(ImageStorageExtensions.DeletedKeyFor(firstKey)));
        Assert.True(factory.ImageStorage.Files.ContainsKey(secondKey));
    }

    [Fact]
    public async Task Upload_of_something_that_is_not_an_image_returns_photo_invalid_type()
    {
        var (client, providerId) = await ClientWithProviderAsync();

        var response = await client.PutAsync(MyPhotoUrl, PhotoForm("not a photo"u8.ToArray(), "fake.jpg"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("photo_invalid_type", await ReadCodeAsync(response));
        Assert.Null((await LoadProviderAsync(providerId)).PhotoKey);
    }

    [Fact]
    public async Task Upload_of_a_gif_returns_photo_invalid_type()
    {
        var (client, _) = await ClientWithProviderAsync();
        // Smallest valid GIF: a 1x1 image.
        var gif = Convert.FromBase64String("R0lGODlhAQABAIAAAP///wAAACH5BAEAAAAALAAAAAABAAEAAAICRAEAOw==");

        var response = await client.PutAsync(MyPhotoUrl, PhotoForm(gif, "photo.gif"));

        Assert.Equal("photo_invalid_type", await ReadCodeAsync(response));
    }

    [Fact]
    public async Task Upload_over_5_mb_returns_photo_too_large()
    {
        var (client, _) = await ClientWithProviderAsync();

        var response = await client.PutAsync(MyPhotoUrl, PhotoForm(new byte[6 * 1024 * 1024]));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("photo_too_large", await ReadCodeAsync(response));
    }

    [Fact]
    public async Task Upload_with_too_many_pixels_returns_photo_too_large()
    {
        var (client, _) = await ClientWithProviderAsync();
        // 9000 x 5000 = 45 MP, over the 40 MP limit; a plain PNG of that size weighs only a few KB.
        var huge = ImageBytes(SKEncodedImageFormat.Png, 9000, 5000);

        var response = await client.PutAsync(MyPhotoUrl, PhotoForm(huge));

        Assert.Equal("photo_too_large", await ReadCodeAsync(response));
    }

    [Fact]
    public async Task Upload_without_the_photo_field_returns_photo_missing()
    {
        var (client, _) = await ClientWithProviderAsync();
        var form = new MultipartFormDataContent { { new StringContent("x"), "other" } };

        var response = await client.PutAsync(MyPhotoUrl, form);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("photo_missing", await ReadCodeAsync(response));
    }

    [Theory]
    [InlineData(ProviderStatus.Suspended)]
    [InlineData(ProviderStatus.Rejected)]
    public async Task A_suspended_or_rejected_ficha_cannot_change_its_photo(ProviderStatus status)
    {
        var (client, providerId) = await ClientWithProviderAsync();
        await SetStatusAsync(providerId, status);

        var upload = await client.PutAsync(MyPhotoUrl, PhotoForm(ImageBytes(SKEncodedImageFormat.Jpeg)));
        var delete = await client.DeleteAsync(MyPhotoUrl);

        Assert.Equal(HttpStatusCode.Conflict, upload.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, delete.StatusCode);
    }

    // ---------- Owner removes the photo ----------

    [Fact]
    public async Task Owner_can_remove_the_photo()
    {
        var (client, providerId) = await ClientWithProviderAsync();
        await client.PutAsync(MyPhotoUrl, PhotoForm(ImageBytes(SKEncodedImageFormat.Jpeg)));
        var key = (await LoadProviderAsync(providerId)).PhotoKey!;

        var response = await client.DeleteAsync(MyPhotoUrl);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Null((await LoadProviderAsync(providerId)).PhotoKey);
        Assert.False(factory.ImageStorage.Files.ContainsKey(key));
        Assert.True(factory.ImageStorage.Files.ContainsKey(ImageStorageExtensions.DeletedKeyFor(key)));
    }

    [Fact]
    public async Task Deleting_the_ficha_moves_its_photo_file_to_deleted()
    {
        var (client, providerId) = await ClientWithProviderAsync();
        await client.PutAsync(MyPhotoUrl, PhotoForm(ImageBytes(SKEncodedImageFormat.Jpeg)));
        var key = (await LoadProviderAsync(providerId)).PhotoKey!;

        await client.DeleteAsync(MyProviderUrl);

        Assert.False(factory.ImageStorage.Files.ContainsKey(key));
        Assert.True(factory.ImageStorage.Files.ContainsKey(ImageStorageExtensions.DeletedKeyFor(key)));
    }

    // ---------- "Editada" mark ----------

    [Fact]
    public async Task Photo_change_on_a_pending_ficha_does_not_mark_it()
    {
        var (client, providerId) = await ClientWithProviderAsync();

        await client.PutAsync(MyPhotoUrl, PhotoForm(ImageBytes(SKEncodedImageFormat.Jpeg)));

        Assert.False((await LoadProviderAsync(providerId)).HasUnreviewedChanges);
    }

    [Fact]
    public async Task Photo_change_on_a_published_ficha_marks_it_for_review()
    {
        var (client, providerId) = await ClientWithProviderAsync();
        await SetStatusAsync(providerId, ProviderStatus.Published);

        await client.PutAsync(MyPhotoUrl, PhotoForm(ImageBytes(SKEncodedImageFormat.Jpeg)));

        Assert.True((await LoadProviderAsync(providerId)).HasUnreviewedChanges);
    }

    [Fact]
    public async Task Data_edit_on_a_published_ficha_marks_it_but_not_on_a_pending_one()
    {
        var (pendingClient, pendingId) = await ClientWithProviderAsync();
        var (publishedClient, publishedId) = await ClientWithProviderAsync();
        await SetStatusAsync(publishedId, ProviderStatus.Published);

        await pendingClient.PutAsJsonAsync(MyProviderUrl, ProviderBody(lastName: "Edited"));
        await publishedClient.PutAsJsonAsync(MyProviderUrl, ProviderBody(lastName: "Edited"));

        Assert.False((await LoadProviderAsync(pendingId)).HasUnreviewedChanges);
        Assert.True((await LoadProviderAsync(publishedId)).HasUnreviewedChanges);
    }

    [Fact]
    public async Task Admin_edit_does_not_mark_the_ficha()
    {
        var (_, providerId) = await ClientWithProviderAsync();
        await SetStatusAsync(providerId, ProviderStatus.Published);

        var response = await AdminClient().PutAsJsonAsync($"/api/admin/providers/{providerId}", ProviderBody(lastName: "Fixed"));

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.False((await LoadProviderAsync(providerId)).HasUnreviewedChanges);
    }

    [Fact]
    public async Task Edited_fichas_show_in_the_admin_filter_until_marked_as_reviewed()
    {
        var (client, providerId) = await ClientWithProviderAsync();
        await SetStatusAsync(providerId, ProviderStatus.Published);
        await client.PutAsync(MyPhotoUrl, PhotoForm(ImageBytes(SKEncodedImageFormat.Jpeg)));

        Assert.Contains(providerId, await UnreviewedIdsAsync());

        var markReviewed = await AdminClient().PostAsync($"/api/admin/providers/{providerId}/mark-reviewed", null);

        Assert.Equal(HttpStatusCode.NoContent, markReviewed.StatusCode);
        Assert.DoesNotContain(providerId, await UnreviewedIdsAsync());
        Assert.False((await LoadProviderAsync(providerId)).HasUnreviewedChanges);
    }

    [Fact]
    public async Task Publishing_clears_the_mark()
    {
        var (_, providerId) = await ClientWithProviderAsync();
        await SetStatusAsync(providerId, ProviderStatus.Suspended);
        await WithDbAsync(db => db.Providers.Where(p => p.Id == providerId)
            .ExecuteUpdateAsync(s => s.SetProperty(p => p.HasUnreviewedChanges, true)));

        (await AdminClient().PostAsync($"/api/admin/providers/{providerId}/publish", null)).EnsureSuccessStatusCode();

        Assert.False((await LoadProviderAsync(providerId)).HasUnreviewedChanges);
    }

    [Fact]
    public async Task Mark_reviewed_of_a_missing_ficha_returns_404()
    {
        var response = await AdminClient().PostAsync("/api/admin/providers/999999/mark-reviewed", null);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    // ---------- Admin removes the photo ----------

    [Fact]
    public async Task Admin_can_remove_the_photo_and_the_ficha_keeps_its_status()
    {
        var (client, providerId) = await ClientWithProviderAsync();
        await SetStatusAsync(providerId, ProviderStatus.Published);
        await client.PutAsync(MyPhotoUrl, PhotoForm(ImageBytes(SKEncodedImageFormat.Jpeg)));
        var key = (await LoadProviderAsync(providerId)).PhotoKey!;

        var response = await AdminClient().DeleteAsync($"/api/admin/providers/{providerId}/photo");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        var provider = await LoadProviderAsync(providerId);
        Assert.Null(provider.PhotoKey);
        Assert.Equal(ProviderStatus.Published, provider.Status);
        Assert.False(factory.ImageStorage.Files.ContainsKey(key));
        Assert.True(factory.ImageStorage.Files.ContainsKey(ImageStorageExtensions.DeletedKeyFor(key)));
    }

    [Fact]
    public async Task A_user_who_is_not_admin_cannot_remove_a_photo_from_the_admin_endpoint()
    {
        var (client, providerId) = await ClientWithProviderAsync();

        var response = await client.DeleteAsync($"/api/admin/providers/{providerId}/photo");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    // ---------- Helpers ----------

    private const int OfferingId = 1;
    private HttpClient? adminClient;

    // A plain image (red rectangle) encoded in the given format.
    private static byte[] ImageBytes(SKEncodedImageFormat format, int width = 800, int height = 600)
    {
        using var bitmap = new SKBitmap(width, height);
        bitmap.Erase(SKColors.Red);
        using var image = SKImage.FromBitmap(bitmap);
        using var data = image.Encode(format, 90);
        return data.ToArray();
    }

    private static MultipartFormDataContent PhotoForm(byte[] bytes, string fileName = "photo.jpg")
    {
        var file = new ByteArrayContent(bytes);
        file.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
        return new MultipartFormDataContent { { file, "photo", fileName } };
    }

    private async Task<HttpClient> SignedInClientAsync(string? subject = null)
    {
        var client = factory.CreateClient();
        var token = FakeGoogleTokenValidator.TokenFor(subject ?? Guid.NewGuid().ToString("N"));
        (await client.PostAsJsonAsync("/api/auth/google", new GoogleSignInDto(token))).EnsureSuccessStatusCode();
        return client;
    }

    // Signed in as the bootstrap admin (see AuthApiFactory).
    private HttpClient AdminClient() => adminClient ??= SignedInClientAsync("admin").GetAwaiter().GetResult();

    private async Task<(HttpClient Client, int ProviderId)> ClientWithProviderAsync()
    {
        var client = await SignedInClientAsync();
        var response = await client.PostAsJsonAsync("/api/providers", ProviderBody());
        response.EnsureSuccessStatusCode();
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return (client, json.RootElement.GetProperty("id").GetInt32());
    }

    private static object ProviderBody(string lastName = "Test") => new
    {
        type = "Individual",
        firstName = "Ana",
        lastName,
        phoneNumber = $"+549228{Random.Shared.Next(1_000_000, 9_999_999)}",
        offeringIds = new[] { OfferingId },
        acceptedTerms = true
    };

    private async Task<List<int>> UnreviewedIdsAsync()
    {
        var page = await AdminClient().GetFromJsonAsync<JsonElement>("/api/admin/providers?unreviewed=true&pageSize=100");
        return page.GetProperty("items").EnumerateArray().Select(item => item.GetProperty("id").GetInt32()).ToList();
    }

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
