namespace Azul.Api.Services.Images;

public static class ImageStorageExtensions
{
    public const string DeletedPrefix = "deleted/";

    public static string DeletedKeyFor(string key) => DeletedPrefix + key;

    // For photos that stop being used, after the database already stopped pointing to them. If moving fails, the
    // file simply stays where it was (an orphan in the bucket), so it is logged and the request still succeeds.
    public static async Task ArchiveQuietlyAsync(this IImageStorage storage, string key, ILogger logger)
    {
        try
        {
            await storage.ArchiveAsync(key);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Could not move photo file {PhotoKey} to the deleted folder", key);
        }
    }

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
