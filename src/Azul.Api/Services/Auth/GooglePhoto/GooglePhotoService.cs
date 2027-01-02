using Azul.Api.Data;
using Microsoft.EntityFrameworkCore;
using SkiaSharp;

namespace Azul.Api.Services.Auth.GooglePhoto;

// Offers the Google account picture as the ficha photo. The picture URL is the one saved on each sign-in
// (AppUser.PictureUrl, from the ID token). The photo is not saved here: the front crops it and uploads it
// like any other photo.
public class GooglePhotoService(AppDbContext dbContext, IGooglePictureFetcher fetcher) : IGooglePhotoService
{
    private static readonly Dictionary<SKEncodedImageFormat, string> AllowedFormats = new()
    {
        [SKEncodedImageFormat.Jpeg] = "image/jpeg",
        [SKEncodedImageFormat.Png] = "image/png",
        [SKEncodedImageFormat.Webp] = "image/webp",
    };

    // Google's pictures are 512 px at most here; this only keeps a wrong file from being decoded.
    private const int MaxSide = 2048;

    public async Task<GooglePhoto?> GetAsync(Guid userId, CancellationToken cancellationToken)
    {
        var pictureUrl = await dbContext.Users
            .Where(user => user.Id == userId)
            .Select(user => user.PictureUrl)
            .SingleOrDefaultAsync(cancellationToken);

        var url = GooglePictureUrl.ToFetch(pictureUrl);
        if (url is null)
        {
            return null;
        }

        var bytes = await fetcher.FetchAsync(url, cancellationToken);
        if (bytes is null)
        {
            return null;
        }

        using var codec = SKCodec.Create(new MemoryStream(bytes));
        if (codec is null
            || !AllowedFormats.TryGetValue(codec.EncodedFormat, out var contentType)
            || codec.Info.Width > MaxSide
            || codec.Info.Height > MaxSide)
        {
            return null;
        }

        using var bitmap = SKBitmap.Decode(codec);
        if (bitmap is null || DefaultAvatarDetector.LooksLikeDefault(bitmap))
        {
            return null;
        }

        return new GooglePhoto(bytes, contentType);
    }
}
