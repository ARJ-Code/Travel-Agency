using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TravelAgency.DataBase.Core;
using TravelAgency.Domain.Users;

namespace TravelAgency.DataBase.Configurations;

public class TouristConfiguration : EntityConfiguration<Tourist>
{
    protected override bool ConfigureKey => false;

    public override void ConfigureEntity(EntityTypeBuilder<Tourist> builder)
    {
        builder.HasOne(x => x.UserIdentity).WithOne().HasForeignKey<Tourist>(x => x.UserIdentityId);
        builder.Property(x => x.StripeCustomerId).HasMaxLength(255);
    }
}