namespace Azul.Api.Services.Providers;

public interface IProviderPhotoService
{
    // The signed-in user's own ficha (/api/me/provider/photo).
    Task UploadMineAsync(Guid userId, IFormFile? photo);
    Task DeleteMineAsync(Guid userId);

    // DELETE /api/admin/providers/{id}/photo
    Task DeleteAsync(int providerId);
}
