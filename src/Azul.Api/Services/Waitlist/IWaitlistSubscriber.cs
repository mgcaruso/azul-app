namespace Azul.Api.Services.Waitlist;

// Where the waitlist emails end up. Brevo in production; only the log in development without a Brevo key.
public interface IWaitlistSubscriber
{
    Task SubscribeAsync(string email);
}
