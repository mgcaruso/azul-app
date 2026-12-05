using Azul.Api.Entities;

namespace Azul.Api.DTOs.Providers;

public class ProviderSaveDto
{
    public ProviderType? Type { get; set; }

    // Individual: nombre y apellido. El service arma DisplayName.
    public string? FirstName { get; set; }
    public string? LastName { get; set; }

    // Emprendimiento y Negocio: la marca.
    public string? DisplayName { get; set; }

    public string? Description { get; set; }
    // No photo here: only the photo upload endpoint writes Provider.PhotoKey.
    // Hace falta al menos uno de los dos teléfonos. Formato internacional: +54 9 2281 40-1234 (WhatsApp), +54 2281 45-6789 (fijo).
    public string? PhoneNumber { get; set; }
    public string? CallPhone { get; set; }
    public string? ExtraUrl { get; set; }
    public string? InstagramUsername { get; set; }
    public string? Address { get; set; }
    public string? Hours { get; set; }

    public List<int> OfferingIds { get; set; } = [];

    // Services the owner could not find in the catalog (free text, at most 5). With at least one, OfferingIds can be empty.
    // On edit, null keeps the current pending suggestions and an array replaces them (resolved ones are kept).
    public List<string>? SuggestedServices { get; set; }

    // La casilla del formulario; con esto el service crea el ProviderConsent.
    public bool AcceptedTerms { get; set; }
}
