namespace Azul.Api.DTOs.Providers;

// Answer of PUT /api/me/provider/photo: the public URL of the new photo, ready to show.
public class ProviderPhotoDto
{
    public required string PhotoUrl { get; set; }
}
