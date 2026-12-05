using Azul.Api.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Azul.Api.Data.Configurations;

public class OfferingSuggestionConfiguration : IEntityTypeConfiguration<OfferingSuggestion>
{
    public const string PendingPerProviderIndex = "IX_OfferingSuggestions_ProviderId_NormalizedText_Pending";

    public void Configure(EntityTypeBuilder<OfferingSuggestion> s)
    {
        // Resolved suggestions are a record: they stay when the ficha, the account or the offering goes away.
        s.HasOne(x => x.Provider)
            .WithMany(p => p.OfferingSuggestions)
            .HasForeignKey(x => x.ProviderId)
            .OnDelete(DeleteBehavior.SetNull);

        s.HasOne<AppUser>()
            .WithMany()
            .HasForeignKey(x => x.UserId)
            .OnDelete(DeleteBehavior.SetNull);

        s.HasOne(x => x.Offering)
            .WithMany()
            .HasForeignKey(x => x.OfferingId)
            .OnDelete(DeleteBehavior.SetNull);

        // The admin groups pending suggestions by this value.
        s.HasIndex(x => x.NormalizedText);

        s.HasIndex(x => x.ProviderId);

        // A ficha cannot have the same pending suggestion twice.
        s.HasIndex(x => new { x.ProviderId, x.NormalizedText })
            .IsUnique()
            .HasFilter($"\"Status\" = {(int)OfferingSuggestionStatus.Pending}")
            .HasDatabaseName(PendingPerProviderIndex);
    }
}
