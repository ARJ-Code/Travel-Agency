using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TravelAgency.DataBase.Core;
using TravelAgency.Domain;

namespace TravelAgency.DataBase.Configurations;

public class UserIdentityConfiguration : EntityConfiguration<UserIdentity>
{
    public override void ConfigureEntity(EntityTypeBuilder<UserIdentity> builder)
    {
        builder.HasIndex(x => new { x.IdentityDocument, x.Nationality }).IsUnique();
    }
}