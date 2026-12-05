using Azul.Api.DTOs.Suggestions;
using Azul.Api.Services.Suggestions;
using Microsoft.AspNetCore.Mvc;

namespace Azul.Api.Controllers;

[ApiController]
[Route("api/admin/service-suggestions")]
public class AdminServiceSuggestionsController(IServiceSuggestionService suggestionService) : AdminControllerBase
{
    [HttpGet]
    [ProducesResponseType<List<ServiceSuggestionGroupDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<List<ServiceSuggestionGroupDto>>> GetGroups()
    {
        return Ok(await suggestionService.GetGroupsAsync());
    }

    [HttpPost("assign")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult> Assign([FromBody] ServiceSuggestionAssignDto dto)
    {
        await suggestionService.AssignAsync(dto);
        return NoContent();
    }

    [HttpPost("dismiss")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult> Dismiss([FromBody] ServiceSuggestionDismissDto dto)
    {
        await suggestionService.DismissAsync(dto);
        return NoContent();
    }
}
