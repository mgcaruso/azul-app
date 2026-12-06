namespace Azul.Api.DTOs.Waitlist;

public class WaitlistJoinDto
{
    public string Email { get; set; } = string.Empty;

    // Honeypot: the form hides this field, so people leave it empty. If it comes filled, a bot sent it.
    public string? Website { get; set; }
}
