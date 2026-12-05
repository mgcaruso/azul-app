namespace Azul.Api.Services.Images;

public static class ImageStorageExtensions
{
    // For files that are no longer used, after the database already stopped pointing to them. If deleting fails,
    // the only cost is an orphan file in the bucket, so it is logged and the request still succeeds.
    public static async Task DeleteQuietlyAsync(this IImageStorage storage, string key, ILogger logger)
    {
        try
        {
            await storage.DeleteAsync(key);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Could not delete photo file {PhotoKey}", key);
        }
    }
}
