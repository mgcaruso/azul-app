using Azul.Api.Common.Exceptions;
using Azul.Api.Data;
using Azul.Api.DTOs.Providers;
using Azul.Api.Entities;
using Azul.Api.Services.Images;
using Microsoft.EntityFrameworkCore;

namespace Azul.Api.Services.Providers;

// The ficha photo. This is the only code that writes Provider.PhotoKey. Every upload gets a new key
// (providers/{id}/{guid}.webp), so the CDN can cache a file forever and a changed photo never shows the old one.
public class ProviderPhotoService(
    AppDbContext dbContext,
    PhotoProcessor photoProcessor,
    IImageStorage imageStorage,
    IConfiguration configuration,
    ILogger<ProviderPhotoService> logger) : IProviderPhotoService
{
    private readonly string photoBaseUrl = configuration["Photos:BaseUrl"]
        ?? throw new InvalidOperationException("Missing configuration Photos:BaseUrl.");

    // PUT /api/me/provider/photo: on a published ficha the new photo is public right away and the ficha is
    // marked for the admin to look at later ("Editada"). On a pending one the admin sees it when publishing.
    public async Task<ProviderPhotoDto> UploadMineAsync(Guid userId, IFormFile? photo)
    {
        if (photo is null || photo.Length == 0)
        {
            throw PhotoErrors.Missing();
        }

        if (photo.Length > PhotoProcessor.MaxFileBytes)
        {
            throw PhotoErrors.TooLarge();
        }

        var provider = await GetMineAsync(userId);
        EnsureOwnerCanChange(provider);

        await using var input = photo.OpenReadStream();
        using var webp = await photoProcessor.ToSquareWebpAsync(input);

        var newKey = $"providers/{provider.Id}/{Guid.NewGuid():N}.webp";
        await imageStorage.SaveAsync(newKey, webp, PhotoProcessor.ContentType);

        var oldKey = provider.PhotoKey;
        provider.PhotoKey = newKey;
        MarkChangedByOwner(provider);

        try
        {
            await dbContext.SaveChangesAsync();
        }
        catch
        {
            // The database still points to the old photo: the new file would be an orphan.
            await imageStorage.DeleteQuietlyAsync(newKey, logger);
            throw;
        }

        // Only after saving: if anything failed before, the ficha still shows the old photo.
        if (oldKey is not null)
        {
            await imageStorage.DeleteQuietlyAsync(oldKey, logger);
        }

        logger.LogInformation("Photo uploaded for ficha {ProviderId}", provider.Id);
        return new ProviderPhotoDto { PhotoUrl = photoBaseUrl + newKey };
    }

    // DELETE /api/me/provider/photo
    public async Task DeleteMineAsync(Guid userId)
    {
        var provider = await GetMineAsync(userId);
        EnsureOwnerCanChange(provider);
        await RemovePhotoAsync(provider, byOwner: true);
    }

    // DELETE /api/admin/providers/{id}/photo: the admin takes down a bad photo; the ficha stays as it is.
    public async Task DeleteAsync(int providerId)
    {
        var provider = await dbContext.Providers.FirstOrDefaultAsync(p => p.Id == providerId)
                       ?? throw new NotFoundException("provider", providerId);
        await RemovePhotoAsync(provider, byOwner: false);
    }

    private async Task RemovePhotoAsync(Provider provider, bool byOwner)
    {
        var oldKey = provider.PhotoKey;
        if (oldKey is null)
        {
            return;
        }

        provider.PhotoKey = null;
        if (byOwner)
        {
            MarkChangedByOwner(provider);
        }
        else
        {
            provider.UpdatedAt = DateTime.UtcNow;
        }

        await dbContext.SaveChangesAsync();
        await imageStorage.DeleteQuietlyAsync(oldKey, logger);
        logger.LogInformation("Photo removed from ficha {ProviderId}", provider.Id);
    }

    private async Task<Provider> GetMineAsync(Guid userId)
    {
        return await dbContext.Providers.FirstOrDefaultAsync(p => p.UserId == userId)
               ?? throw new NotFoundException("provider", userId);
    }

    // Same rule as editing the ficha: Suspended and Rejected are read-only for the owner.
    private static void EnsureOwnerCanChange(Provider provider)
    {
        if (provider.Status is not (ProviderStatus.Pending or ProviderStatus.Published))
        {
            throw new ConflictException("invalid_status_transition",
                $"The photo of a ficha with status {provider.Status} cannot be changed.");
        }
    }

    private static void MarkChangedByOwner(Provider provider)
    {
        provider.UpdatedAt = DateTime.UtcNow;
        if (provider.Status == ProviderStatus.Published)
        {
            provider.HasUnreviewedChanges = true;
        }
    }
}
