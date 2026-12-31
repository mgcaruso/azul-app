using Azul.Api.DTOs.Metrics;

namespace Azul.Api.Services.Metrics;

public interface IMetricsService
{
    Task<AdminMetricsDto> GetAdminMetricsAsync(int? days);

    Task<MetricsComparisonDto> GetComparisonAsync(DateTimeOffset since);
}
