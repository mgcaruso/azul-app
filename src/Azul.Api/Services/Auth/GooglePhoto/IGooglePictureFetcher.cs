namespace Azul.Api.Services.Auth.GooglePhoto;

// Downloads the picture. Null when it cannot be had (error, timeout, too big): the person just picks a photo.
public interface IGooglePictureFetcher
{
    Task<byte[]?> FetchAsync(Uri url, CancellationToken cancellationToken);
}
