using Azul.Api.Common.Pagination;
using Azul.Api.Common.Search;
using Azul.Api.Common.Security;
using Azul.Api.Data;
using Azul.Api.DTOs.Users;
using Azul.Api.Entities;
using Microsoft.EntityFrameworkCore;

namespace Azul.Api.Services.Users;

public class AdminUserService(AppDbContext dbContext) : IAdminUserService
{
    // GET /api/admin/users: newest first, one query for the page (logins, role and ficha as subqueries).
    public async Task<PagedResult<AdminUserListItemDto>> GetListAsync(AdminUserSearchQuery query)
    {
        var users = dbContext.Users.AsQueryable();

        if (!string.IsNullOrWhiteSpace(query.Text))
        {
            var pattern = LikePattern.Contains(query.Text.Trim());
            users = users.Where(u =>
                SearchText.Matches(u.DisplayName, pattern) || SearchText.Matches(u.Email, pattern));
        }

        if (query.HasProvider is { } hasProvider)
        {
            users = users.Where(u => (u.Provider != null) == hasProvider);
        }

        if (query.IsAdmin is { } isAdmin)
        {
            users = users.Where(u => AdminUserIds().Contains(u.Id) == isAdmin);
        }

        if (query.Since is { } since)
        {
            var sinceUtc = since.UtcDateTime;
            users = users.Where(u => u.CreatedAt >= sinceUtc);
        }

        return await users
            .OrderByDescending(u => u.CreatedAt)
            .ThenBy(u => u.Id)
            .Select(u => new AdminUserListItemDto
            {
                Id = u.Id,
                DisplayName = u.DisplayName,
                Email = u.Email,
                CreatedAt = u.CreatedAt,
                HasGoogleLogin = dbContext.UserLogins.Any(l => l.UserId == u.Id),
                IsAdmin = AdminUserIds().Contains(u.Id),
                Provider = u.Provider == null
                    ? null
                    : new AdminUserProviderDto
                    {
                        Id = u.Provider.Id,
                        DisplayName = u.Provider.DisplayName,
                        Status = u.Provider.Status
                    }
            })
            .PaginateAsync(query);
    }

    // GET /api/admin/users/summary?since=
    public async Task<AdminUserSummaryDto> GetSummaryAsync(DateTimeOffset? since)
    {
        var total = await dbContext.Users.CountAsync();
        var withProvider = await dbContext.Users.CountAsync(u => u.Provider != null);

        var summary = new AdminUserSummaryDto
        {
            Total = total,
            WithProvider = withProvider,
            WithoutProvider = total - withProvider,
            Since = since
        };

        if (since is { } value)
        {
            var sinceUtc = value.UtcDateTime;
            var newUsers = dbContext.Users.Where(u => u.CreatedAt >= sinceUtc);
            summary.NewSince = await newUsers.CountAsync();
            summary.NewWithoutProviderSince = await newUsers.CountAsync(u => u.Provider == null);
        }

        return summary;
    }

    private IQueryable<Guid> AdminUserIds() =>
        from userRole in dbContext.UserRoles
        join role in dbContext.Roles on userRole.RoleId equals role.Id
        where role.Name == AppRoles.Admin
        select userRole.UserId;
}
