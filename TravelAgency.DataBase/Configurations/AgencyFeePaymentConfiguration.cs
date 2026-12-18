using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TravelAgency.DataBase.Core;
using TravelAgency.Domain;

namespace TravelAgency.DataBase.Configurations;

public class AgencyFeePaymentConfiguration : EntityConfiguration<AgencyFeePayment>
{
    public override void ConfigureEntity(EntityTypeBuilder<AgencyFeePayment> builder)
    {
        builder.HasOne(p => p.Agency).WithMany().HasForeignKey(p => p.AgencyId).OnDelete(DeleteBehavior.Cascade);
        builder.Property(p => p.Amount).HasPrecision(18, 2);
        builder.Property(p => p.Currency).HasMaxLength(3).IsFixedLength();
        builder.Property(p => p.ProviderPaymentId).HasMaxLength(255);
        builder.Property(p => p.Status).HasMaxLength(24);
        builder.HasIndex(p => p.ProviderPaymentId).IsUnique();
    }
}
