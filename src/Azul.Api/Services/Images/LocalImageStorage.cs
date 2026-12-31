namespace Azul.Api.Services.Images;

// Development storage: files go to wwwroot/photos and UseStaticFiles serves them (Photos:BaseUrl points there).
public class LocalImageStorage(IWebHostEnvironment environment) : IImageStorage
{
    private readonly string root = Path.Combine(environment.ContentRootPath, "wwwroot", "photos");

    public async Task SaveAsync(string key, Stream content, string contentType)
    {
        var path = PathFor(key);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        await using var file = File.Create(path);
        await content.CopyToAsync(file);
    }

    public Task DeleteAsync(string key)
    {
        // File.Delete does not fail when the file does not exist.
        File.Delete(PathFor(key));
        return Task.CompletedTask;
    }

    public Task ArchiveAsync(string key)
    {
        var source = PathFor(key);
        if (!File.Exists(source))
        {
            return Task.CompletedTask;
        }

        var destination = PathFor(ImageStorageExtensions.DeletedKeyFor(key));
        Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
        File.Move(source, destination, overwrite: true);
        return Task.CompletedTask;
    }

    private string PathFor(string key) => Path.Combine(root, key);
}
