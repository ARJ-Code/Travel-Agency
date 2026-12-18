using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TravelAgency.DataBase.Core;
using TravelAgency.Domain;

namespace TravelAgency.DataBase.Configurations;

public class AgencyFeeConfiguration : EntityConfiguration<AgencyFee>
{
    public override void ConfigureEntity(EntityTypeBuilder<AgencyFee> builder)
    {
        builder.Property(f => f.Amount).HasPrecision(18, 2);
        builder.Property(f => f.Currency).HasMaxLength(3);
        builder.HasIndex(f => f.From);
    }
}
