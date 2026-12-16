using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TravelAgency.DataBase.Core;
using TravelAgency.Domain.Users;

namespace TravelAgency.DataBase.Configurations;

public class SavedPaymentMethodConfiguration : EntityConfiguration<SavedPaymentMethod>
{
    public override void ConfigureEntity(EntityTypeBuilder<SavedPaymentMethod> builder)
    {
        builder.HasOne<Tourist>().WithMany().HasForeignKey(m => m.TouristId).OnDelete(DeleteBehavior.Cascade);
        builder.Property(m => m.ProviderMethodId).HasMaxLength(255);
        builder.Property(m => m.Type).HasMaxLength(50);
        builder.Property(m => m.Label).HasMaxLength(200);
        builder.HasIndex(m => new { m.TouristId, m.ProviderMethodId }).IsUnique();
        builder.HasOne<TravelAgency.Domain.Agency>().WithMany().HasForeignKey(m => m.AgencyId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(m => new { m.AgencyId, m.ProviderMethodId }).IsUnique();
    }
}
