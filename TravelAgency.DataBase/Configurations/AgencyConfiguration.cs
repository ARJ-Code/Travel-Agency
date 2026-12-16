using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TravelAgency.DataBase.Core;
using TravelAgency.Domain;

namespace TravelAgency.DataBase.Configurations;

public class AgencyConfiguration : EntityConfiguration<Agency>
{
    public override void ConfigureEntity(EntityTypeBuilder<Agency> builder)
    {
        builder.HasIndex(a => a.Name).IsUnique();
        builder.Property(a => a.LegalName).HasMaxLength(200);
        builder.Property(a => a.TaxId).HasMaxLength(50);
        builder.HasOne(x => x.Country).WithMany().HasForeignKey(x => x.CountryCode).HasPrincipalKey(c => c.Code)
            .OnDelete(DeleteBehavior.Restrict);
        builder.Property(a => a.Phone).HasMaxLength(30);
        builder.Property(a => a.ContactEmail).HasMaxLength(254);
        builder.Property(a => a.Website).HasMaxLength(300);
        builder.Property(a => a.Description).HasMaxLength(2000);
        builder.Property(a => a.Status).HasMaxLength(20);
        builder.Property(a => a.RejectionReason).HasMaxLength(1000);
        builder.Property(a => a.RegistrationFee).HasPrecision(18, 2);
        builder.Property(a => a.Currency).HasMaxLength(3);
        builder.HasIndex(a => a.Status);
        builder.Property(a => a.CancellationPolicy).HasJsonConversion();
        builder.Property(a => a.StripeCustomerId).HasMaxLength(255);
        builder.HasOne(a => a.Logo).WithMany().HasForeignKey(a => a.LogoId).OnDelete(DeleteBehavior.SetNull);
    }
}
