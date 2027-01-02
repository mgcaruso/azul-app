namespace Azul.Api.Services.Auth.GooglePhoto;

public record GooglePhoto(byte[] Bytes, string ContentType);

public interface IGooglePhotoService
{
    // The signed-in person's Google picture at 512 px, or null when there is none to offer (no picture,
    // Google's default initial, or it could not be downloaded).
    Task<GooglePhoto?> GetAsync(Guid userId, CancellationToken cancellationToken);
}
