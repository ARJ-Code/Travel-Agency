using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TravelAgency.DataBase.Core;
using TravelAgency.Domain.Services;

namespace TravelAgency.DataBase.Configurations;

public class FacilityConfiguration : EntityConfiguration<Facility>
{
    public override void ConfigureEntity(EntityTypeBuilder<Facility> builder)
    {
        builder.HasIndex(x => x.Name).IsUnique();
    }
}