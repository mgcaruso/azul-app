using Azul.Api.Common.Security;
using Azul.Api.DTOs.Suggestions;
using Azul.Api.Services.Suggestions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Azul.Api.Controllers;

[ApiController]
[Route("api/offering-suggestions")]
public class OfferingSuggestionsController(IOfferingSuggestionService suggestionService) : ControllerBase
{
    // Somebody asks for a service the catalog does not have (e.g. a search with no results). Signing in is optional.
    [HttpPost]
    [EnableRateLimiting("offering-suggestion")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult> Create([FromBody] OfferingSuggestionCreateDto dto)
    {
        Guid? userId = User.Identity?.IsAuthenticated == true ? User.GetUserId() : null;
        await suggestionService.CreateAsync(userId, dto);
        return NoContent();
    }
}
