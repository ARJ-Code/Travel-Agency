using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TravelAgency.DataBase.Core;
using TravelAgency.Domain.Services;

namespace TravelAgency.DataBase.Configurations;

public class TouristPlaceConfiguration : EntityConfiguration<TouristPlace>
{
    public override void ConfigureEntity(EntityTypeBuilder<TouristPlace> builder)
    {
        builder.HasIndex(x => x.Name).IsUnique();
        builder.HasOne(t => t.Image).WithMany().HasForeignKey(t => t.ImageId);
    }
}