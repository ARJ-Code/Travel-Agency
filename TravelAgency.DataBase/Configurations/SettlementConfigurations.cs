using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TravelAgency.DataBase.Core;
using TravelAgency.Domain;

namespace TravelAgency.DataBase.Configurations;

public class CommissionRateConfiguration : EntityConfiguration<CommissionRate>
{
    public override void ConfigureEntity(EntityTypeBuilder<CommissionRate> builder)
    {
        builder.Property(r => r.Kind).HasMaxLength(16);
        builder.Property(r => r.Rate).HasPrecision(5, 2);
        builder.HasIndex(r => new { r.Kind, r.From });
    }
}

public class LedgerEntryConfiguration : EntityConfiguration<LedgerEntry>
{
    public override void ConfigureEntity(EntityTypeBuilder<LedgerEntry> builder)
    {
        builder.HasOne<Agency>().WithMany().HasForeignKey(e => e.AgencyId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<Settlement>().WithMany().HasForeignKey(e => e.SettlementId).OnDelete(DeleteBehavior.SetNull);
        builder.Property(e => e.Type).HasMaxLength(16);
        builder.Property(e => e.SaleType).HasMaxLength(16);
        builder.Property(e => e.Amount).HasPrecision(18, 2);
        builder.Property(e => e.CommissionRate).HasPrecision(5, 2);
        builder.Property(e => e.Commission).HasPrecision(18, 2);
        builder.Property(e => e.Net).HasPrecision(18, 2);
        builder.Property(e => e.Currency).HasMaxLength(3).IsFixedLength();
        builder.HasIndex(e => new { e.AgencyId, e.SettlementId, e.CreatedAt });
    }
}

public class SettlementConfiguration : EntityConfiguration<Settlement>
{
    public override void ConfigureEntity(EntityTypeBuilder<Settlement> builder)
    {
        builder.HasOne(s => s.Agency).WithMany().HasForeignKey(s => s.AgencyId).OnDelete(DeleteBehavior.Cascade);
        builder.Property(s => s.Amount).HasPrecision(18, 2);
        builder.Property(s => s.Currency).HasMaxLength(3).IsFixedLength();
        builder.Property(s => s.Status).HasMaxLength(16);
        builder.Property(s => s.TransferReference).HasMaxLength(200);
        builder.Property(s => s.ProviderPaymentId).HasMaxLength(255);
        builder.Property(s => s.PayoutHolder).HasMaxLength(200);
        builder.Property(s => s.PayoutBank).HasMaxLength(200);
        builder.Property(s => s.PayoutAccountNumber).HasMaxLength(64);
        builder.HasIndex(s => s.ProviderPaymentId).IsUnique();
        builder.HasIndex(s => new { s.AgencyId, s.Status });
    }
}

public class AgencyPayoutAccountConfiguration : IEntityTypeConfiguration<AgencyPayoutAccount>
{
    public void Configure(EntityTypeBuilder<AgencyPayoutAccount> builder)
    {
        builder.HasKey(a => a.AgencyId);
        builder.HasOne<Agency>().WithOne().HasForeignKey<AgencyPayoutAccount>(a => a.AgencyId).OnDelete(DeleteBehavior.Cascade);
        builder.Property(a => a.Holder).HasMaxLength(200);
        builder.Property(a => a.Bank).HasMaxLength(200);
        builder.Property(a => a.AccountNumber).HasMaxLength(64);
        builder.Property(a => a.Currency).HasMaxLength(3).IsFixedLength();
    }
}
