namespace Azul.Api.DTOs.Metrics;

// Things to look at today. They do not depend on the period.
public class MetricsAttentionDto
{
    // Fichas waiting for review for more than 2 days.
    public int PendingOverTwoDays { get; set; }

    // Service suggestions not assigned nor dismissed yet.
    public int PendingSuggestions { get; set; }

    // Accounts created in the last 7 days that have no ficha.
    public int RecentAccountsWithoutProvider { get; set; }
}
