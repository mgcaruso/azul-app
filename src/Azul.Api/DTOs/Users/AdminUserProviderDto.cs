using Azul.Api.Entities;

namespace Azul.Api.DTOs.Users;

// The ficha of a user, as shown in the admin users list.
public class AdminUserProviderDto
{
    public int Id { get; set; }
    public required string DisplayName { get; set; }
    public ProviderStatus Status { get; set; }
}
