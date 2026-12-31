namespace Azul.Api.DTOs.Metrics;

// Current state of all fichas. Does not depend on the period.
public class ProvidersByStatusDto
{
    public int Published { get; set; }

    public int Pending { get; set; }

    public int Rejected { get; set; }

    public int Suspended { get; set; }

    // Published fichas edited by their owner and not reviewed yet.
    public int Edited { get; set; }

    // Median hours from sending a ficha to its first publication, for fichas published in the period.
    // Fichas loaded by an admin (no owner) are left out: they are published right away. Null when there is no data.
    public double? MedianHoursToPublish { get; set; }
}
