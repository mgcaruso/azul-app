using Azul.Api.Common.Pagination;
using Azul.Api.DTOs.Providers;
using Azul.Api.Services.Providers;
using Microsoft.AspNetCore.Mvc;

namespace Azul.Api.Controllers;

[ApiController]
[Route("api/admin/providers")]
public class AdminProvidersController(
    IProviderReadService providerReadService,
    IProviderWriteService providerWriteService,
    IProviderPhotoService providerPhotoService) : AdminControllerBase
{
    [HttpPut("{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult> Update(int id, [FromBody] ProviderSaveDto dto)
    {
        await providerWriteService.UpdateAsync(id, dto);
        return NoContent();
    }

    [HttpDelete("{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult> Delete(int id)
    {
        await providerWriteService.DeleteAsync(id);
        return NoContent();
    }

    [HttpPost("{id:int}/publish")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult> Publish(int id)
    {
        await providerWriteService.PublishAsync(id);
        return NoContent();
    }

    [HttpPost("{id:int}/suspend")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult> Suspend(int id)
    {
        await providerWriteService.SuspendAsync(id);
        return NoContent();
    }

    [HttpPost("{id:int}/reject")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult> Reject(int id)
    {
        await providerWriteService.RejectAsync(id);
        return NoContent();
    }

    // The ficha was edited by its owner and the admin checked it: it leaves the "Editadas" list.
    [HttpPost("{id:int}/mark-reviewed")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult> MarkReviewed(int id)
    {
        await providerWriteService.MarkReviewedAsync(id);
        return NoContent();
    }

    // Takes down the photo of a ficha (for example an inappropriate one). The ficha keeps its status.
    [HttpDelete("{id:int}/photo")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult> DeletePhoto(int id)
    {
        await providerPhotoService.DeleteAsync(id);
        return NoContent();
    }

    [HttpGet("duplicates")]
    [ProducesResponseType<List<DuplicateGroupDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<List<DuplicateGroupDto>>> GetDuplicates()
    {
        return await providerReadService.GetDuplicateGroupsAsync();
    }

    [HttpGet("{id:int}")]
    [ProducesResponseType<AdminProviderDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<AdminProviderDto>> GetById(int id)
    {
        return await providerReadService.GetAdminByIdAsync(id);
    }

    [HttpGet]
    [ProducesResponseType<PagedResult<AdminProviderListItemDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResult<AdminProviderListItemDto>>> GetAll(
        [FromQuery] AdminProviderSearchQuery query)
    {
        return await providerReadService.GetAdminListAsync(query);
    }
}
