namespace Azul.Api.DTOs.Metrics;

// GET /api/admin/metrics?days=
public class AdminMetricsQuery
{
    // Length of the period, counting back from now (7, 30...). Empty: since the beginning.
    public int? Days { get; set; }
}
