using System.Collections.Concurrent;
using Azul.Api.Services.Images;

namespace Azul.Api.Tests.Images;

// Keeps uploaded photos in memory, so tests never write files into the API folder.
public class InMemoryImageStorage : IImageStorage
{
    public ConcurrentDictionary<string, byte[]> Files { get; } = new();

    public async Task SaveAsync(string key, Stream content, string contentType)
    {
        using var copy = new MemoryStream();
        await content.CopyToAsync(copy);
        Files[key] = copy.ToArray();
    }

    public Task DeleteAsync(string key)
    {
        Files.TryRemove(key, out _);
        return Task.CompletedTask;
    }

    public Task ArchiveAsync(string key)
    {
        if (Files.TryRemove(key, out var content))
        {
            Files[ImageStorageExtensions.DeletedKeyFor(key)] = content;
        }

        return Task.CompletedTask;
    }
}
