namespace Azul.Api.DTOs.Metrics;

// The time since a moment, next to the same length of time right before it.
public class MetricsComparisonDto
{
    public DateTime GeneratedAt { get; set; }

    public MetricsCohortDto Before { get; set; } = new();

    public MetricsCohortDto After { get; set; } = new();
}
