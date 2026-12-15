using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TravelAgency.DataBase.Core;
using TravelAgency.Domain.Audit;

namespace TravelAgency.DataBase.Configurations;

public class AuditEntryConfiguration : EntityConfiguration<AuditEntry>
{
    public override void ConfigureEntity(EntityTypeBuilder<AuditEntry> builder)
    {
        builder.Property(a => a.UserRole).HasMaxLength(50);
        builder.Property(a => a.Action).HasMaxLength(100);
        builder.Property(a => a.TargetType).HasMaxLength(50);
        builder.Property(a => a.Data).HasColumnType("jsonb");
        builder.HasIndex(a => a.CreatedAt);
        builder.HasIndex(a => a.AgencyId);
        builder.HasIndex(a => a.TargetId);
    }
}
