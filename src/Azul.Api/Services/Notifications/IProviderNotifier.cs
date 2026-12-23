namespace Azul.Api.Services.Notifications;

// Emails about fichas. Brevo in production; only the log in development without a Brevo key.
// Callers treat a failure as non-fatal: the ficha is already saved when these run.
public interface IProviderNotifier
{
    // To the owner, the first time their ficha is published.
    Task SendProviderPublishedAsync(ProviderPublishedNotice notice);

    // To the admin, when someone creates a ficha.
    Task SendNewProviderAsync(NewProviderNotice notice);
}

// Name is how the email greets the owner; ProviderName is the name of the ficha.
public record ProviderPublishedNotice(int ProviderId, string Email, string Name, string ProviderName, string PublicCode);

public record NewProviderNotice(int ProviderId, string ProviderName);
