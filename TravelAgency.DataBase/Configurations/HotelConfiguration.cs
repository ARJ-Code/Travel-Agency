using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TravelAgency.DataBase.Core;
using TravelAgency.Domain.Services;

namespace TravelAgency.DataBase.Configurations;

public class HotelConfiguration : EntityConfiguration<Hotel>
{
    public override void ConfigureEntity(EntityTypeBuilder<Hotel> builder)
    {
        builder.HasIndex(x => x.Name).IsUnique();
        builder.HasOne(h => h.TouristPlace).WithMany(p => p.Hotels).HasForeignKey(h => h.TouristPlaceId);
        builder.HasOne(h => h.Image).WithMany().HasForeignKey(h => h.ImageId);
    }
}