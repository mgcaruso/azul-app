using System.ComponentModel.DataAnnotations;
using Azul.Api.Common.PublicCodes;

namespace Azul.Api.Entities;

public class Provider
{
    public int Id { get; set; }

    // Code in the public URL (/prestadores/k7Qx2mPa). Set once when the ficha is created and never
    // changed; Id stays the internal key (admin, foreign keys, /api/me).
    [MaxLength(PublicCodeGenerator.MaxLength)]
    public string PublicCode { get; set; } = PublicCodeGenerator.New();

    public ProviderType Type { get; set; }

    // Individual: "Nombre Apellido", lo arma el service. Emprendimiento y Negocio: la marca.
    [MaxLength(100)]
    public required string DisplayName { get; set; }

    // Solo Individual.
    [MaxLength(50)]
    public string? FirstName { get; set; }

    [MaxLength(50)]
    public string? LastName { get; set; }

    [MaxLength(500)]
    public string? Description { get; set; }

    [MaxLength(200)]
    public string? PhotoKey { get; set; }

    // Obligatoria para Business.
    [MaxLength(150)]
    public string? Address { get; set; }

    [MaxLength(200)]
    public string? Hours { get; set; }

    public ProviderStatus Status { get; set; } = ProviderStatus.Pending;

    public DateTime? FirstPublishedAt { get; set; }

    // The owner changed the data or the photo of a published ficha and no admin has looked at it yet
    // ("Editada" in the panel). Publishing or "mark reviewed" clears it.
    public bool HasUnreviewedChanges { get; set; }

    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }

    // Cómo contactar a la ficha. Una fila por ficha (1 a 1).
    public ProviderContact Contact { get; set; } = null!;

    public List<ProviderOffering> Offerings { get; set; } = [];

    public List<ProviderConsent> Consents { get; set; } = [];

    // Services the owner asked for that are not in the catalog (pending, assigned or dismissed).
    public List<OfferingSuggestion> OfferingSuggestions { get; set; } = [];

    // Por ahora, como no está decidido cómo se va a lanzar la app, y para hacer precargas masivas para testear performance, nos quedamos con que el user sea opcional.
    public Guid? UserId { get; set; }
    public AppUser? User { get; set; }
}
