using Azul.Api.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Azul.Api.Data.Configurations;

public class OfferingConfiguration : IEntityTypeConfiguration<Offering>
{
    public void Configure(EntityTypeBuilder<Offering> o)
    {
        // The database fills it in on insert, so every way of creating a service (admin, seeder, SQL script) gets a date.
        o.Property(x => x.CreatedAt)
            .HasDefaultValueSql("now()");

        // No se puede borrar una categoría que tiene servicios (el service responde 409).
        o.HasOne(x => x.Category)
            .WithMany(c => c.Offerings)
            .HasForeignKey(x => x.CategoryId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
