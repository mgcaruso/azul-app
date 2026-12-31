namespace Azul.Api.DTOs.Metrics;

public class WeeklyCountDto
{
    // Monday of the week, Argentina time.
    public DateOnly WeekStart { get; set; }

    public int Count { get; set; }
}
