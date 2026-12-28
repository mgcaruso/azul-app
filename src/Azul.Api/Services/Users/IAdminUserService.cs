using Azul.Api.Common.Pagination;
using Azul.Api.DTOs.Users;

namespace Azul.Api.Services.Users;

// Read-only view of the users for the admin panel.
public interface IAdminUserService
{
    Task<PagedResult<AdminUserListItemDto>> GetListAsync(AdminUserSearchQuery query);
    Task<AdminUserSummaryDto> GetSummaryAsync(DateTimeOffset? since);
}
