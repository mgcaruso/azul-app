namespace Azul.Api.Services.Images;

// Where photo files live. Development uses a local folder; production uses Cloudflare R2 behind the CDN.
// The database only keeps the key (providers/12/abc.webp); the public URL is Photos:BaseUrl + key.
public interface IImageStorage
{
    Task SaveAsync(string key, Stream content, string contentType);

    // Deleting a key that does not exist is not an error. Only for files no ficha ever pointed to.
    Task DeleteAsync(string key);

    // For a photo that stops being used (removed, replaced, or its ficha deleted): the file moves to
    // deleted/{key} instead of disappearing, so a mistake can be undone by hand. In R2 a lifecycle rule
    // on the "deleted/" prefix removes it for good after 90 days. A key that does not exist is not an error.
    Task ArchiveAsync(string key);
}
