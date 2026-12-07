using System.Net.Http.Json;
using Azul.Api.Common.Exceptions;
using Microsoft.Extensions.Options;

namespace Azul.Api.Services.Waitlist;

// Adds the email to the waitlist contact list in Brevo (POST /v3/contacts). With updateEnabled, an email that is
// already a contact is added to the list instead of failing, so duplicates need no special handling.
public class BrevoWaitlistSubscriber(
    HttpClient httpClient,
    IOptions<BrevoOptions> options,
    ILogger<BrevoWaitlistSubscriber> logger) : IWaitlistSubscriber
{
    public const string BaseUrl = "https://api.brevo.com/v3/";

    public async Task SubscribeAsync(string email)
    {
        var body = new
        {
            email,
            listIds = new[] { options.Value.WaitlistListId },
            updateEnabled = true
        };

        HttpResponseMessage response;
        try
        {
            response = await httpClient.PostAsJsonAsync("contacts", body);
        }
        catch (HttpRequestException ex)
        {
            logger.LogError(ex, "Brevo could not be reached to add a waitlist contact");
            throw Unavailable();
        }

        if (!response.IsSuccessStatusCode)
        {
            // Brevo's error body has a code and a message, never the API key, so it is safe to log.
            var error = await response.Content.ReadAsStringAsync();
            logger.LogError("Brevo answered {StatusCode} adding a waitlist contact: {BrevoError}",
                (int)response.StatusCode, error);
            throw Unavailable();
        }
    }

    private static ServiceUnavailableException Unavailable() =>
        new("waitlist_unavailable", "The waitlist could not be saved. Try again later.");
}
