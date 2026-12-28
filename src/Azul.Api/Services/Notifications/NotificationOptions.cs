namespace Azul.Api.Services.Notifications;

// Emails the API sends on its own (section "Notifications"). None of these values is secret; the Brevo key is
// Brevo:ApiKey. The text of each email lives in a Brevo transactional template, so the copy can change without a
// deploy. A template id of 0 means "not set up yet": that email is skipped with a warning in the log.
public class NotificationOptions
{
    // Front address used to build the links in the emails, without a trailing slash.
    public string SiteUrl { get; set; } = "";

    // Who gets the "new ficha to review" email (the admin inbox).
    public string AdminEmail { get; set; } = "";

    // Brevo template sent to the owner the first time their ficha is published.
    public long ProviderPublishedTemplateId { get; set; }

    // Brevo template sent to AdminEmail when someone creates a ficha.
    public long NewProviderTemplateId { get; set; }
}
