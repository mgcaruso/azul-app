namespace Azul.Api.DTOs.Metrics;

public class ThinCategoryDto
{
    public int Id { get; set; }

    public required string Name { get; set; }

    // Published fichas with at least one service in this category (each ficha counted once).
    public int Published { get; set; }

    // Launch:ProvidersPerCategory.
    public int Goal { get; set; }
}
