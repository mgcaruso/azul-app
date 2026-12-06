using Azul.Api.DTOs.Waitlist;
using Azul.Api.Services.Waitlist;
using Microsoft.AspNetCore.Mvc;

namespace Azul.Api.Controllers;

[ApiController]
[Route("api/admin/waitlist")]
public class AdminWaitlistController(IWaitlistService waitlistService) : AdminControllerBase
{
    [HttpGet]
    [ProducesResponseType<List<WaitlistEntryDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<List<WaitlistEntryDto>>> GetAll()
    {
        return Ok(await waitlistService.GetAllAsync());
    }

    [HttpDelete]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<ActionResult> DeleteAll()
    {
        await waitlistService.DeleteAllAsync();
        return NoContent();
    }
}
