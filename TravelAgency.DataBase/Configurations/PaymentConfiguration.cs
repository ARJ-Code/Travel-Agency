using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TravelAgency.DataBase.Core;
using TravelAgency.Domain.Payments;

namespace TravelAgency.DataBase.Configurations;

public class PaymentConfiguration : EntityConfiguration<Payment>
{
    public override void ConfigureEntity(EntityTypeBuilder<Payment> builder)
    {
        builder.HasOne(p => p.UserIdentity).WithMany().HasForeignKey(p => p.UserIdentityId);
    }
}