using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TravelAgency.Core;
using TravelAgency.DataBase.Core;
using TravelAgency.Domain.Payments;

namespace TravelAgency.DataBase.Configurations;

public class PaymentConfiguration : EntityConfiguration<Payment>
{
    public override void ConfigureEntity(EntityTypeBuilder<Payment> builder)
    {
        builder.HasOne(p => p.UserIdentity).WithMany().HasForeignKey(p => p.UserIdentityId);
        builder.Property(p => p.Price).HasPrecision(18, 2);
        builder.Property(p => p.RefundedAmount).HasPrecision(18, 2);
        builder.Property(p => p.Currency).HasMaxLength(3).IsFixedLength();
        builder.Property(p => p.Provider).HasMaxLength(16).HasDefaultValue(PaymentProviders.Counter);
        builder.Property(p => p.Status).HasMaxLength(24).HasDefaultValue(PaymentStatus.Completed);
        builder.Property(p => p.ProviderPaymentId).HasMaxLength(255);
        // a payment of the provider pays once
        builder.HasIndex(p => p.ProviderPaymentId).IsUnique();
    }
}
