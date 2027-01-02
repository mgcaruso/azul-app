using System.Collections.Concurrent;
using Azul.Api.Services.Auth.GooglePhoto;

namespace Azul.Api.Tests.Auth;

// Replaces Google's picture hosts in the tests: answers with the bytes set for each URL, or null (failed download).
public class FakeGooglePictureFetcher : IGooglePictureFetcher
{
    public ConcurrentDictionary<Uri, byte[]> Pictures { get; } = new();
    public ConcurrentBag<Uri> Requested { get; } = new();

    public Task<byte[]?> FetchAsync(Uri url, CancellationToken cancellationToken)
    {
        Requested.Add(url);
        return Task.FromResult(Pictures.TryGetValue(url, out var bytes) ? bytes : null);
    }
}
