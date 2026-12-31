namespace Azul.Api.DTOs.Metrics;

// Counts within the requested period.
public class MetricsSummaryDto
{
    public int NewAccounts { get; set; }

    public int ProvidersSent { get; set; }

    // Fichas published for the first time in the period.
    public int ProvidersPublished { get; set; }

    // Median minutes from creating the account to sending the ficha. Null when there is no data.
    public double? MedianSignupMinutes { get; set; }
}
