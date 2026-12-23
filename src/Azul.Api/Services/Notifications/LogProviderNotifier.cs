namespace Azul.Api.Services.Notifications;

// Development without a Brevo key: the email only goes to the log, so the flow can be tried without sending
// real emails. Production never uses it (Brevo:ApiKey is required there).
public class LogProviderNotifier(ILogger<LogProviderNotifier> logger) : IProviderNotifier
{
    public Task SendProviderPublishedAsync(ProviderPublishedNotice notice)
    {
        logger.LogInformation("Email 'ficha published' (no Brevo key, not sent) for provider {ProviderId}",
            notice.ProviderId);
        return Task.CompletedTask;
    }

    public Task SendNewProviderAsync(NewProviderNotice notice)
    {
        logger.LogInformation("Email 'new ficha' (no Brevo key, not sent) for provider {ProviderId}",
            notice.ProviderId);
        return Task.CompletedTask;
    }
}
