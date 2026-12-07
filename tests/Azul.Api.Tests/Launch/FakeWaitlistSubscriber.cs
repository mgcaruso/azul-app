using System.Collections.Concurrent;
using Azul.Api.Services.Waitlist;

namespace Azul.Api.Tests.Launch;

// Keeps the emails in memory instead of sending them to Brevo.
public class FakeWaitlistSubscriber : IWaitlistSubscriber
{
    private readonly ConcurrentQueue<string> emails = new();

    public IReadOnlyCollection<string> Emails => emails.ToArray();

    public Task SubscribeAsync(string email)
    {
        emails.Enqueue(email);
        return Task.CompletedTask;
    }
}
