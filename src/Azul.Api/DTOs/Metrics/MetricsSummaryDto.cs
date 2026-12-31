namespace Azul.Api.DTOs.Metrics;

// Counts within the requested period.
public class MetricsSummaryDto
{
    public int NewAccounts { get; set; }

    public int ProvidersSent { get; set; }

    // Fichas published for the first time in the period.
    public int ProvidersPublished { get; set; }

    // Fichas of the period sent within 24 hours of creating the account: the signup form itself.
    public int SameDaySignups { get; set; }

    // Fichas of the period sent later than that: the person left and came back.
    public int ReturnedLater { get; set; }

    // Median minutes from creating the account to sending the ficha, same-day fichas only. Null when there is no data.
    public double? MedianSignupMinutes { get; set; }
}
