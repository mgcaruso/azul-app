namespace Azul.Api.Services.Auth.GooglePhoto;

// The HttpClient is set up in ServiceCollectionExtensions: short timeout and no redirects (a redirect could
// leave Google's hosts).
public class GooglePictureFetcher(HttpClient httpClient, ILogger<GooglePictureFetcher> logger) : IGooglePictureFetcher
{
    // A 512 px picture is well under this; anything bigger is not what we asked for.
    public const int MaxBytes = 2 * 1024 * 1024;

    public async Task<byte[]?> FetchAsync(Uri url, CancellationToken cancellationToken)
    {
        try
        {
            using var response = await httpClient.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            if (!response.IsSuccessStatusCode || response.Content.Headers.ContentLength > MaxBytes)
            {
                return null;
            }

            await using var body = await response.Content.ReadAsStreamAsync(cancellationToken);
            using var buffer = new MemoryStream();
            var chunk = new byte[81920];
            int read;
            while ((read = await body.ReadAsync(chunk, cancellationToken)) > 0)
            {
                if (buffer.Length + read > MaxBytes)
                {
                    return null;
                }
                buffer.Write(chunk, 0, read);
            }

            return buffer.ToArray();
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException)
        {
            logger.LogWarning(e, "Could not download the Google picture");
            return null;
        }
    }
}
