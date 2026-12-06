using System.ComponentModel.DataAnnotations;

namespace Azul.Api.Entities;

// A neighbor who asked to get one email when the guide opens. Deleted after that email is sent.
public class WaitlistEntry
{
    public int Id { get; set; }

    // Trimmed and lowercase. Unique: signing up twice keeps one row.
    [MaxLength(254)]
    public required string Email { get; set; }

    // Which privacy text the person accepted (see WaitlistService.ConsentVersion).
    [MaxLength(20)]
    public required string ConsentVersion { get; set; }

    public DateTime CreatedAt { get; set; }
}
