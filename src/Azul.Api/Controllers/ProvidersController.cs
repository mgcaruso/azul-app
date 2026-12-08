using System.Security.Claims;
using Azul.Api.Common.Launch;
using Azul.Api.Common.Pagination;
using Azul.Api.Common.Security;
using Azul.Api.DTOs.Providers;
using Azul.Api.Services.Providers;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Azul.Api.Controllers;

[ApiController]
[Route("api/providers")]
public class ProvidersController(
    IProviderReadService providerReadService,
    IProviderWriteService providerWriteService) : ControllerBase
{
    [HttpGet("{id:int}")]
    [HiddenDuringPrelaunch]
    [ProducesResponseType<ProviderDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ProviderDto>> GetById(int id)
    {
        return Ok(await providerReadService.GetByIdAsync(id));
    }

    // The public ficha by the code in its URL. The numeric route above stays so old links
    // (/prestadores/12) still work: the front looks them up by id and redirects to the code.
    // The constraint asks for a leading letter (as every code has), so a number only matches
    // {id:int} and the two routes never clash. "featured" is a literal route and wins over this one.
    [HttpGet("{code:regex(^[[a-zA-Z]][[a-zA-Z0-9]]{{0,11}}$)}")]
    [HiddenDuringPrelaunch]
    [ProducesResponseType<ProviderDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ProviderDto>> GetByPublicCode(string code)
    {
        return Ok(await providerReadService.GetByPublicCodeAsync(code));
    }

    [HttpGet("/api/offerings/{offeringId:int}/providers")]
    [HiddenDuringPrelaunch]
    [ProducesResponseType<PagedResult<ProviderSummaryDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PagedResult<ProviderSummaryDto>>> GetByOffering(
        int offeringId, [FromQuery] PageQuery pageQuery)
    {
        return Ok(await providerReadService.GetByOfferingAsync(offeringId, pageQuery));
    }

    // Alta de proveedor ("Sumá tu negocio"): siempre queda en estado Pending, el admin la revisa y la publica.
    [HttpPost]
    [Authorize]
    [EnableRateLimiting("provider-signup")]
    [ProducesResponseType<ProviderDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)] 
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ProviderDto>> Create([FromBody] ProviderSaveDto dto)
    {
        // user id obtenido de la cookie
        var userId = User.GetUserId();
        var created = await providerWriteService.CreateAsync(userId, dto);
        return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
    }

    [HttpGet("featured")]
    [HiddenDuringPrelaunch]
    [ProducesResponseType<List<ProviderSummaryDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<List<ProviderSummaryDto>>> GetFeatured()
    {
        return Ok(await providerReadService.GetFeaturedAsync());
    }
}
