using Azul.Api.Entities;
using Azul.Api.DTOs.Offerings;

namespace Azul.Api.DTOs.Providers;

public class ProviderDto
{
    public int Id { get; set; }

    // Goes in the public URL (/prestadores/{publicCode}).
    public required string PublicCode { get; set; }
    public required string DisplayName { get; set; }
    public ProviderType Type { get; set; }
    public string? Description { get; set; }
    public string? PhotoUrl { get; set; }
    public string? PhoneNumber { get; set; }
    public string? CallPhone { get; set; }
    public string? ExtraUrl { get; set; }
    public string? InstagramUsername { get; set; }
    public string? Address { get; set; }
    public string? Hours { get; set; }
    public MainCategoryDto? MainCategory { get; set; }
    public List<OfferingSummaryDto> Offerings { get; set; } = [];
}
