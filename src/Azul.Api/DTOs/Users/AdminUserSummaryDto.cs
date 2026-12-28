namespace Azul.Api.DTOs.Users;

// Counters shown above the users list. The "since" ones are null when no date was sent.
public class AdminUserSummaryDto
{
    public int Total { get; set; }
    public int WithProvider { get; set; }
    public int WithoutProvider { get; set; }
    public DateTimeOffset? Since { get; set; }
    public int? NewSince { get; set; }
    public int? NewWithoutProviderSince { get; set; }
}
