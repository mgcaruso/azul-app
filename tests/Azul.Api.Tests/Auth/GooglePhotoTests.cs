using System.Net;
using System.Net.Http.Json;
using Azul.Api.Data;
using Azul.Api.DTOs.Auth;
using Azul.Api.Services.Auth.GooglePhoto;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SkiaSharp;

namespace Azul.Api.Tests.Auth;

// GET /api/me/google-photo, the picture URL checks and the default-initial detection.
[Collection(ApiCollection.Name)]
public class GooglePhotoTests(AuthApiFactory factory)
{
    private const string Url = "/api/me/google-photo";

    // ---------- Endpoint ----------

    [Fact]
    public async Task Without_session_returns_401()
    {
        var response = await factory.CreateClient().GetAsync(Url);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Returns_the_picture_asked_for_at_512_px()
    {
        var (client, pictureUrl) = await SignedInWithPictureAsync();
        var bytes = Encode(Photo(), SKEncodedImageFormat.Jpeg);
        factory.GooglePictures.Pictures[GooglePictureUrl.ToFetch(pictureUrl)!] = bytes;

        var response = await client.GetAsync(Url);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("image/jpeg", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal(bytes, await response.Content.ReadAsByteArrayAsync());
        Assert.Contains(factory.GooglePictures.Requested, url => url.AbsoluteUri.EndsWith("=s512-c"));
    }

    [Fact]
    public async Task Google_default_initial_returns_204()
    {
        var (client, pictureUrl) = await SignedInWithPictureAsync();
        factory.GooglePictures.Pictures[GooglePictureUrl.ToFetch(pictureUrl)!] =
            Encode(InitialAvatar(), SKEncodedImageFormat.Jpeg);

        var response = await client.GetAsync(Url);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    [Fact]
    public async Task A_failed_download_or_a_file_that_is_not_an_image_returns_204()
    {
        var (client, pictureUrl) = await SignedInWithPictureAsync();
        Assert.Equal(HttpStatusCode.NoContent, (await client.GetAsync(Url)).StatusCode);

        factory.GooglePictures.Pictures[GooglePictureUrl.ToFetch(pictureUrl)!] = "<html>no</html>"u8.ToArray();
        Assert.Equal(HttpStatusCode.NoContent, (await client.GetAsync(Url)).StatusCode);
    }

    [Fact]
    public async Task A_picture_outside_Google_is_never_downloaded()
    {
        // The fake sign-in leaves https://example.com/<subject>.jpg as the picture.
        var client = factory.CreateClient();
        var subject = Guid.NewGuid().ToString("N");
        (await client.PostAsJsonAsync("/api/auth/google", new GoogleSignInDto(FakeGoogleTokenValidator.TokenFor(subject))))
            .EnsureSuccessStatusCode();

        var response = await client.GetAsync(Url);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.DoesNotContain(factory.GooglePictures.Requested, url => url.AbsoluteUri.Contains(subject));
    }

    // ---------- URL checks ----------

    [Theory]
    [InlineData("https://lh3.googleusercontent.com/a/ACg8oc=s96-c", "https://lh3.googleusercontent.com/a/ACg8oc=s512-c")]
    [InlineData("https://lh3.googleusercontent.com/a/ACg8oc", "https://lh3.googleusercontent.com/a/ACg8oc=s512-c")]
    [InlineData("https://lh3.googleusercontent.com/a-/ABC=s96-c-k-no?x=1", "https://lh3.googleusercontent.com/a-/ABC=s512-c")]
    public void Google_pictures_are_asked_for_at_512_px(string pictureUrl, string expected)
    {
        Assert.Equal(expected, GooglePictureUrl.ToFetch(pictureUrl)?.AbsoluteUri);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("http://lh3.googleusercontent.com/a/x")]
    [InlineData("https://example.com/a.jpg")]
    [InlineData("https://googleusercontent.com.evil.com/a")]
    [InlineData("https://evilgoogleusercontent.com/a")]
    [InlineData("https://user@lh3.googleusercontent.com/a")]
    [InlineData("https://lh3.googleusercontent.com:8443/a")]
    [InlineData("file:///etc/passwd")]
    public void Anything_else_is_not_fetched(string? pictureUrl)
    {
        Assert.Null(GooglePictureUrl.ToFetch(pictureUrl));
    }

    // ---------- Default-initial detection ----------

    [Theory]
    [InlineData(SKEncodedImageFormat.Png)]
    [InlineData(SKEncodedImageFormat.Jpeg)]
    public void The_initial_on_a_flat_color_is_the_default(SKEncodedImageFormat format)
    {
        using var decoded = SKBitmap.Decode(Encode(InitialAvatar(), format));

        Assert.True(DefaultAvatarDetector.LooksLikeDefault(decoded));
    }

    [Fact]
    public void A_photo_is_not_the_default()
    {
        using var decoded = SKBitmap.Decode(Encode(Photo(), SKEncodedImageFormat.Jpeg));

        Assert.False(DefaultAvatarDetector.LooksLikeDefault(decoded));
    }

    [Fact]
    public void A_photo_on_a_plain_wall_is_not_the_default()
    {
        // Half of it one flat color, the rest a face-like gradient: still a photo.
        using var bitmap = Photo();
        using (var canvas = new SKCanvas(bitmap))
        {
            canvas.DrawRect(0, 0, 512, 256, new SKPaint { Color = new SKColor(235, 235, 230) });
        }

        Assert.False(DefaultAvatarDetector.LooksLikeDefault(bitmap));
    }

    [Theory]
    [InlineData(SKEncodedImageFormat.Png)]
    [InlineData(SKEncodedImageFormat.Jpeg)]
    public void A_flat_illustration_is_not_the_default(SKEncodedImageFormat format)
    {
        // Few flat colors, like Google's illustrated avatars: a face and hair on a flat background.
        var bitmap = Flat(new SKColor(0xB3, 0xE5, 0xFC));
        using (var canvas = new SKCanvas(bitmap))
        {
            canvas.DrawCircle(256, 230, 110, new SKPaint { Color = new SKColor(0x5D, 0x40, 0x37), IsAntialias = true });
            canvas.DrawCircle(256, 250, 90, new SKPaint { Color = new SKColor(0xF1, 0xC2, 0x9B), IsAntialias = true });
            canvas.DrawOval(256, 520, 180, 150, new SKPaint { Color = new SKColor(0xE5, 0x39, 0x35), IsAntialias = true });
        }
        using var decoded = SKBitmap.Decode(Encode(bitmap, format));

        Assert.False(DefaultAvatarDetector.LooksLikeDefault(decoded));
    }

    [Fact]
    public void A_black_logo_on_white_is_not_the_default()
    {
        using var bitmap = Flat(SKColors.White);
        using (var canvas = new SKCanvas(bitmap))
        using (var font = new SKFont(SKTypeface.Default, 300))
        {
            canvas.DrawText("P", 256, 360, SKTextAlign.Center, font, new SKPaint { Color = SKColors.Black, IsAntialias = true });
        }

        Assert.False(DefaultAvatarDetector.LooksLikeDefault(bitmap));
    }

    [Fact]
    public void A_two_color_logo_in_a_color_that_is_not_white_is_not_the_default()
    {
        using var bitmap = Flat(new SKColor(0x0F, 0x4C, 0x81));
        using (var canvas = new SKCanvas(bitmap))
        {
            canvas.DrawCircle(256, 256, 120, new SKPaint { Color = new SKColor(0xFF, 0xC1, 0x07), IsAntialias = true });
        }

        Assert.False(DefaultAvatarDetector.LooksLikeDefault(bitmap));
    }

    [Fact]
    public void A_white_drawing_up_to_the_edges_is_not_the_default()
    {
        // White on a flat color, like the default, but reaching the border: a logo, not an initial.
        using var bitmap = Flat(new SKColor(0x2E, 0x7D, 0x32));
        using (var canvas = new SKCanvas(bitmap))
        {
            canvas.DrawRect(0, 200, 512, 112, new SKPaint { Color = SKColors.White });
        }

        Assert.False(DefaultAvatarDetector.LooksLikeDefault(bitmap));
    }

    [Fact]
    public void A_flat_color_without_a_letter_is_not_the_default()
    {
        using var bitmap = Flat(new SKColor(0x5C, 0x6B, 0xC0));

        Assert.False(DefaultAvatarDetector.LooksLikeDefault(bitmap));
    }

    // ---------- Helpers ----------

    private async Task<(HttpClient Client, string PictureUrl)> SignedInWithPictureAsync()
    {
        var client = factory.CreateClient();
        var subject = Guid.NewGuid().ToString("N");
        var me = await (await client.PostAsJsonAsync(
                "/api/auth/google", new GoogleSignInDto(FakeGoogleTokenValidator.TokenFor(subject))))
            .EnsureSuccessStatusCode().Content.ReadFromJsonAsync<MeDto>();

        // What a real Google sign-in leaves saved.
        var pictureUrl = $"https://lh3.googleusercontent.com/a/{subject}=s96-c";
        using var scope = factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await dbContext.Users.Where(user => user.Id == me!.Id)
            .ExecuteUpdateAsync(set => set.SetProperty(user => user.PictureUrl, pictureUrl));
        return (client, pictureUrl);
    }

    private static SKBitmap Flat(SKColor color)
    {
        var bitmap = new SKBitmap(512, 512);
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear(color);
        return bitmap;
    }

    // Like Google's default: a white letter on a flat color, antialiased.
    private static SKBitmap InitialAvatar()
    {
        var bitmap = new SKBitmap(512, 512);
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear(new SKColor(0x5C, 0x6B, 0xC0));
        using var paint = new SKPaint { Color = SKColors.White, IsAntialias = true };
        using var font = new SKFont(SKTypeface.Default, 300);
        canvas.DrawText("M", 256, 360, SKTextAlign.Center, font, paint);
        return bitmap;
    }

    // Many colors, like a photo: smooth gradients plus some noise.
    private static SKBitmap Photo()
    {
        var bitmap = new SKBitmap(512, 512);
        var random = new Random(7);
        for (var y = 0; y < 512; y++)
        {
            for (var x = 0; x < 512; x++)
            {
                bitmap.SetPixel(x, y, new SKColor(
                    (byte)(x / 2 + random.Next(20)),
                    (byte)(y / 2 + random.Next(20)),
                    (byte)((x + y) / 4 + random.Next(20))));
            }
        }
        return bitmap;
    }

    private static byte[] Encode(SKBitmap bitmap, SKEncodedImageFormat format)
    {
        using (bitmap)
        using (var image = SKImage.FromBitmap(bitmap))
        using (var data = image.Encode(format, 90))
        {
            return data.ToArray();
        }
    }
}
