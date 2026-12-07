namespace Azul.Api.Services.Waitlist;

// Development without a Brevo key: the email only goes to the log, so the form can be tried without touching the
// real list. Production never uses it (Brevo:ApiKey is required there).
public class LogWaitlistSubscriber(ILogger<LogWaitlistSubscriber> logger) : IWaitlistSubscriber
{
    public Task SubscribeAsync(string email)
    {
        logger.LogInformation("Waitlist (no Brevo key, not sent): {Email}", email);
        return Task.CompletedTask;
    }
}
