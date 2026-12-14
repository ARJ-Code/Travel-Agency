using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TravelAgency.DataBase.Core;
using TravelAgency.Domain.Payments;

namespace TravelAgency.DataBase.Configurations;

public class ReserveConfiguration : EntityConfiguration<Reserve>
{
    public override void ConfigureEntity(EntityTypeBuilder<Reserve> builder)
    {
        builder.HasMany(r => r.UserIdentities).WithMany(x=>x.Reserves);
        builder.HasOne(r => r.Package).WithMany(p => p.Reserves).HasForeignKey(r => r.PackageId);
        builder.HasMany(r => r.Offers).WithMany(o => o.Reserves);
    }
}