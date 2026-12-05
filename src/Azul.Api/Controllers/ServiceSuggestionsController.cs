using Azul.Api.Common.Security;
using Azul.Api.DTOs.Suggestions;
using Azul.Api.Services.Suggestions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Azul.Api.Controllers;

[ApiController]
[Route("api/service-suggestions")]
public class ServiceSuggestionsController(IServiceSuggestionService suggestionService) : ControllerBase
{
    // Somebody asks for a service the catalog does not have (e.g. a search with no results). Signing in is optional.
    [HttpPost]
    [EnableRateLimiting("service-suggestion")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult> Create([FromBody] ServiceSuggestionCreateDto dto)
    {
        Guid? userId = User.Identity?.IsAuthenticated == true ? User.GetUserId() : null;
        await suggestionService.CreateAsync(userId, dto);
        return NoContent();
    }
}
