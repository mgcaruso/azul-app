using Azul.Api.DTOs.Waitlist;
using Azul.Api.Services.Waitlist;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Azul.Api.Controllers;

[ApiController]
[Route("api/waitlist")]
public class WaitlistController(IWaitlistService waitlistService) : ControllerBase
{
    // "Te avisamos cuando abra" on the prelaunch page. No session needed.
    [HttpPost]
    [EnableRateLimiting("waitlist")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult> Join([FromBody] WaitlistJoinDto dto)
    {
        await waitlistService.JoinAsync(dto);
        return NoContent();
    }
}
