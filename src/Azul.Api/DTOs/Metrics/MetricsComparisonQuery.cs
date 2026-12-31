namespace Azul.Api.DTOs.Metrics;

// GET /api/admin/metrics/comparison?since=
public class MetricsComparisonQuery
{
    // Moment of the change to measure (for example, a deploy or the start of an ad).
    public DateTimeOffset? Since { get; set; }
}
