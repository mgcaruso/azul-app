namespace Azul.Api.DTOs.Metrics;

// "Métricas de prestadores" tab of the admin panel: only fichas and accounts, no public traffic.
// Fichas and accounts of admins are left out everywhere.
public class AdminMetricsDto
{
    // Same value as the query; null = since the beginning.
    public int? Days { get; set; }

    // When the numbers were calculated. The answer is cached for a few minutes.
    public DateTime GeneratedAt { get; set; }

    public required MetricsSummaryDto Summary { get; set; }

    public required MetricsAttentionDto Attention { get; set; }

    public required ProvidersByStatusDto ByStatus { get; set; }

    // Last 8 weeks (Monday to Sunday, Argentina time), oldest first, the current week last.
    public List<WeeklyCountDto> WeeklyNewProviders { get; set; } = [];

    // Categories still below the goal of fichas, fewest first.
    public List<ThinCategoryDto> ThinCategories { get; set; } = [];
}
