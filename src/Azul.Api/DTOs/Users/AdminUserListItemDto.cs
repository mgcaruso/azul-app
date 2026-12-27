namespace Azul.Api.DTOs.Users;

// One row of the users list in the admin panel.
public class AdminUserListItemDto
{
    public Guid Id { get; set; }
    public required string DisplayName { get; set; }
    public string? Email { get; set; }
    public DateTime CreatedAt { get; set; }

    // The user has signed in with Google at least once. A user created by the admin when loading a
    // ficha for someone else has no login until that person signs in.
    public bool HasGoogleLogin { get; set; }

    public bool IsAdmin { get; set; }

    // Null when the user has no ficha.
    public AdminUserProviderDto? Provider { get; set; }
}
