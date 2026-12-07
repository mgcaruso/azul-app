namespace Azul.Api.DTOs.Prelaunch;

public class PrelaunchCategoryDto
{
    public int Id { get; set; }

    public required string Name { get; set; }

    // Published fichas with at least one service in this category (each ficha counted once).
    public int Published { get; set; }

    // Published compared with ProvidersPerCategory, from 0 to 100 (never more, so a bar does not overflow).
    public int Percent { get; set; }

    // One of the CategoriesToOpen categories with the most published fichas (the ones that would open the guide today).
    public bool IsCandidate { get; set; }
}
