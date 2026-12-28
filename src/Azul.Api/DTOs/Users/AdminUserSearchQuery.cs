using Azul.Api.Common.Pagination;

namespace Azul.Api.DTOs.Users;

// GET /api/admin/users?text=&hasProvider=&isAdmin=&since=&page=&pageSize=
public class AdminUserSearchQuery : PageQuery
{
    // Matches the name or the email, without accents or case.
    public string? Text { get; set; }

    // true: only users with a ficha; false: only users without one; empty: all.
    public bool? HasProvider { get; set; }

    // true: only admins; false: only non-admins; empty: all.
    public bool? IsAdmin { get; set; }

    // Only users created at or after this moment (for example, since an ad started).
    public DateTimeOffset? Since { get; set; }
}
