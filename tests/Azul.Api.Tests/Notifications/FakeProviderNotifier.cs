using System.Collections.Concurrent;
using Azul.Api.Services.Notifications;

namespace Azul.Api.Tests.Notifications;

// Keeps the emails in memory instead of sending them through Brevo. With Fail set, every send throws, as when
// Brevo is down.
public class FakeProviderNotifier : IProviderNotifier
{
    private readonly ConcurrentQueue<ProviderPublishedNotice> published = new();
    private readonly ConcurrentQueue<NewProviderNotice> newProviders = new();

    public bool Fail { get; set; }

    public IReadOnlyCollection<ProviderPublishedNotice> Published => published.ToArray();
    public IReadOnlyCollection<NewProviderNotice> NewProviders => newProviders.ToArray();

    public Task SendProviderPublishedAsync(ProviderPublishedNotice notice)
    {
        if (Fail)
        {
            throw new HttpRequestException("Brevo is down (fake)");
        }

        published.Enqueue(notice);
        return Task.CompletedTask;
    }

    public Task SendNewProviderAsync(NewProviderNotice notice)
    {
        if (Fail)
        {
            throw new HttpRequestException("Brevo is down (fake)");
        }

        newProviders.Enqueue(notice);
        return Task.CompletedTask;
    }
}
