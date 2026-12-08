using Azul.Api.Common.Launch;
using Azul.Api.DTOs.Sitemap;
using Azul.Api.Services.Sitemap;
using Microsoft.AspNetCore.Mvc;

namespace Azul.Api.Controllers;

[ApiController]
[Route("api/sitemap")]
public class SitemapController(ISitemapService sitemapService) : ControllerBase
{
    // Read by the front's Worker to build /sitemap.xml. Hidden during the prelaunch: the Worker then
    // lists only the pages that are always open (home, /sumate, ...).
    [HttpGet]
    [HiddenDuringPrelaunch]
    [ProducesResponseType<SitemapDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<SitemapDto>> Get()
    {
        return Ok(await sitemapService.GetAsync());
    }
}
