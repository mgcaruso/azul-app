namespace Azul.Api.DTOs.Metrics;

// Accounts created between From and To, and what they did. Admins are left out.
public class MetricsCohortDto
{
    public DateTime From { get; set; }

    public DateTime To { get; set; }

    public int Accounts { get; set; }

    // Accounts that have a ficha today, no matter when they sent it.
    public int WithProvider { get; set; }

    // Accounts that sent the ficha within 24 hours. Fair to compare: older accounts had more time to come back.
    public int SameDaySignups { get; set; }

    // SameDaySignups over Accounts, from 0 to 100. Null when there are no accounts.
    public int? SameDayPercent { get; set; }

    public double? MedianSignupMinutes { get; set; }
}
