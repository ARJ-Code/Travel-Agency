using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TravelAgency.DataBase.Core;
using TravelAgency.Domain;

namespace TravelAgency.DataBase.Configurations;

public class CityConfiguration : EntityConfiguration<City>
{
    public override void ConfigureEntity(EntityTypeBuilder<City> builder)
    {
        builder.HasIndex(c => new { c.Name, c.Country }).IsUnique();
    }
}