namespace Azul.Api.Services.Waitlist;

// Brevo settings (section "Brevo"). ApiKey is a secret: user-secrets in development, Secret Manager in production.
// WaitlistListId is the id of the contact list in Brevo (Contacts > Lists), not secret.
public class BrevoOptions
{
    public string ApiKey { get; set; } = "";
    public long WaitlistListId { get; set; }
}
