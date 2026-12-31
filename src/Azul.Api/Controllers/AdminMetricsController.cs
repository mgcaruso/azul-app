using Azul.Api.DTOs.Metrics;
using Azul.Api.Services.Metrics;
using Microsoft.AspNetCore.Mvc;

namespace Azul.Api.Controllers;

// "Métricas de prestadores" tab: fichas and accounts only. Public traffic (Cloudflare) will be a separate endpoint.
[ApiController]
[Route("api/admin/metrics")]
public class AdminMetricsController(IMetricsService metricsService) : AdminControllerBase
{
    [HttpGet]
    [ProducesResponseType<AdminMetricsDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<AdminMetricsDto>> Get([FromQuery] AdminMetricsQuery query)
    {
        return await metricsService.GetAdminMetricsAsync(query.Days);
    }

    [HttpGet("comparison")]
    [ProducesResponseType<MetricsComparisonDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<MetricsComparisonDto>> GetComparison([FromQuery] MetricsComparisonQuery query)
    {
        return await metricsService.GetComparisonAsync(query.Since!.Value);
    }
}
