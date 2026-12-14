using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TravelAgency.DataBase.Core;
using TravelAgency.Domain.Payments;

namespace TravelAgency.DataBase.Configurations;

public class PaymentConfiguration : EntityConfiguration<Payment>
{
    public override void ConfigureEntity(EntityTypeBuilder<Payment> builder)
    {
        builder.HasOne(p => p.UserIdentity).WithMany().HasForeignKey(p => p.UserIdentityId);
        builder.Property(p => p.Price).HasPrecision(18, 2);
        builder.Property(p => p.Currency).HasMaxLength(3).IsFixedLength();
    }
}