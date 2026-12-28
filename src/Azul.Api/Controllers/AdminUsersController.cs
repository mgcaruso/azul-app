using Azul.Api.Common.Pagination;
using Azul.Api.DTOs.Users;
using Azul.Api.Services.Users;
using Microsoft.AspNetCore.Mvc;

namespace Azul.Api.Controllers;

// Read-only list of users for admins. Personal data: no export on purpose.
[ApiController]
[Route("api/admin/users")]
public class AdminUsersController(IAdminUserService adminUserService) : AdminControllerBase
{
    [HttpGet]
    [ProducesResponseType<PagedResult<AdminUserListItemDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<PagedResult<AdminUserListItemDto>>> GetAll([FromQuery] AdminUserSearchQuery query)
    {
        return await adminUserService.GetListAsync(query);
    }

    [HttpGet("summary")]
    [ProducesResponseType<AdminUserSummaryDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<AdminUserSummaryDto>> GetSummary([FromQuery] DateTimeOffset? since)
    {
        return await adminUserService.GetSummaryAsync(since);
    }
}
