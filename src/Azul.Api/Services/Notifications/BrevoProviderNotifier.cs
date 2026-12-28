using System.Net.Http.Json;
using Microsoft.Extensions.Options;

namespace Azul.Api.Services.Notifications;

// Sends the emails with a Brevo transactional template (POST /v3/smtp/email). The API only sends the template id and
// the data (params); sender, subject and text are set in Brevo. Throws when Brevo fails: the caller logs it and moves on.
public class BrevoProviderNotifier(
    HttpClient httpClient,
    IOptions<NotificationOptions> options,
    ILogger<BrevoProviderNotifier> logger) : IProviderNotifier
{
    public const string BaseUrl = "https://api.brevo.com/v3/";

    private NotificationOptions Settings => options.Value;
    private string SiteUrl => Settings.SiteUrl.TrimEnd('/');

    public Task SendProviderPublishedAsync(ProviderPublishedNotice notice)
    {
        // In the template: {{ params.name }}, {{ params.providerName }}, {{ params.myProviderUrl }}, {{ params.publicUrl }}.
        // publicUrl only works once the guide is open (public fichas are hidden during the prelaunch).
        var parameters = new
        {
            name = notice.Name,
            providerName = notice.ProviderName,
            myProviderUrl = $"{SiteUrl}/mi-ficha",
            publicUrl = $"{SiteUrl}/prestadores/{notice.PublicCode}"
        };

        return SendAsync("ficha published", notice.ProviderId, Settings.ProviderPublishedTemplateId,
            notice.Email, notice.Name, parameters);
    }

    public Task SendNewProviderAsync(NewProviderNotice notice)
    {
        if (string.IsNullOrWhiteSpace(Settings.AdminEmail))
        {
            logger.LogWarning("Email 'new ficha' not sent for provider {ProviderId}: Notifications:AdminEmail is not set",
                notice.ProviderId);
            return Task.CompletedTask;
        }

        // In the template: {{ params.providerName }}, {{ params.adminUrl }}.
        var parameters = new
        {
            providerName = notice.ProviderName,
            adminUrl = $"{SiteUrl}/admin/proveedores/{notice.ProviderId}"
        };

        return SendAsync("new ficha", notice.ProviderId, Settings.NewProviderTemplateId,
            Settings.AdminEmail, "Azul Encuentra", parameters);
    }

    private async Task SendAsync(string kind, int providerId, long templateId, string toEmail, string toName,
        object parameters)
    {
        if (templateId <= 0)
        {
            logger.LogWarning("Email '{Kind}' not sent for provider {ProviderId}: its Brevo template id is not set",
                kind, providerId);
            return;
        }

        var body = new
        {
            templateId,
            to = new[] { new { email = toEmail, name = toName } },
            @params = parameters
        };

        var response = await httpClient.PostAsJsonAsync("smtp/email", body);
        if (!response.IsSuccessStatusCode)
        {
            // Brevo's error body has a code and a message, never the API key, so it is safe to put in the log.
            var error = await response.Content.ReadAsStringAsync();
            throw new HttpRequestException($"Brevo answered {(int)response.StatusCode} sending '{kind}': {error}",
                null, response.StatusCode);
        }

        logger.LogInformation("Email '{Kind}' sent for provider {ProviderId}", kind, providerId);
    }
}
