using Azul.Api.DTOs.Prelaunch;
using Azul.Api.Services.Prelaunch;
using Microsoft.AspNetCore.Mvc;

namespace Azul.Api.Controllers;

[ApiController]
[Route("api/prelaunch")]
public class PrelaunchController(IPrelaunchService prelaunchService) : ControllerBase
{
    // Counters of the prelaunch page. Only numbers and category names, no data from any ficha,
    // so it stays open during the prelaunch.
    [HttpGet]
    [ProducesResponseType<PrelaunchDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<PrelaunchDto>> Get()
    {
        return Ok(await prelaunchService.GetAsync());
    }
}
