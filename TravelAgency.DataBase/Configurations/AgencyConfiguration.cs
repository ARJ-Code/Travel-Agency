using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TravelAgency.DataBase.Core;
using TravelAgency.Domain;

namespace TravelAgency.DataBase.Configurations;

public class AgencyConfiguration : EntityConfiguration<Agency>
{
    public override void ConfigureEntity(EntityTypeBuilder<Agency> builder)
    {
        builder.HasIndex(a => a.Name).IsUnique();
    }
}