using Microsoft.EntityFrameworkCore;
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
        builder.Property(r => r.Status).HasMaxLength(24).HasDefaultValue(TravelAgency.Core.ReserveStatus.Confirmed);
        builder.Property(r => r.CancellationPolicy).HasJsonConversion().HasDefaultValueSql("'[]'::jsonb");
        builder.Property(r => r.RefundAmount).HasPrecision(18, 2);
        builder.Property(r => r.Price).HasPrecision(18, 2);
        // the expiry job looks for the pending ones
        builder.HasIndex(r => new { r.Status, r.ExpiresAt });
    }
}