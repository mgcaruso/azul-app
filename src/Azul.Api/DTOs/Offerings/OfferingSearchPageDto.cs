using Azul.Api.Common.Pagination;

namespace Azul.Api.DTOs.Offerings;

// Like PagedResult, plus how many services match in all (for "32 servicios para “clase”" and
// "Mostrando 30 de 32") and how many match the text in each category (for "4 de 9" and
// "Ver 5 más de <Rubro>"). The category counts ignore the category filter, so the picker can show
// them while one category is chosen.
public class OfferingSearchPageDto : PagedResult<OfferingListItemDto>
{
    public int Total { get; set; }

    public List<OfferingCategoryCountDto> CategoryCounts { get; set; } = [];
}

public class OfferingCategoryCountDto
{
    public int CategoryId { get; set; }

    public int Count { get; set; }
}
