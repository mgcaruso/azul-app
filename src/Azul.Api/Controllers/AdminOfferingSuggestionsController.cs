using Azul.Api.DTOs.Suggestions;
using Azul.Api.Services.Suggestions;
using Microsoft.AspNetCore.Mvc;

namespace Azul.Api.Controllers;

[ApiController]
[Route("api/admin/offering-suggestions")]
public class AdminOfferingSuggestionsController(IOfferingSuggestionService suggestionService) : AdminControllerBase
{
    [HttpGet]
    [ProducesResponseType<List<OfferingSuggestionGroupDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<List<OfferingSuggestionGroupDto>>> GetGroups()
    {
        return Ok(await suggestionService.GetGroupsAsync());
    }

    [HttpPost("assign")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult> Assign([FromBody] OfferingSuggestionAssignDto dto)
    {
        await suggestionService.AssignAsync(dto);
        return NoContent();
    }

    [HttpPost("dismiss")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult> Dismiss([FromBody] OfferingSuggestionDismissDto dto)
    {
        await suggestionService.DismissAsync(dto);
        return NoContent();
    }
}
