using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TravelAgency.DataBase.Core;
using TravelAgency.Domain.Offers;

namespace TravelAgency.DataBase.Configurations;

public class HotelOfferConfiguration : EntityConfiguration<HotelOffer>
{
    protected override bool ConfigureKey => false;

    public override void ConfigureEntity(EntityTypeBuilder<HotelOffer> builder)
    {
        builder.HasMany(o => o.Packages).WithMany(p => p.HotelOffers);
        builder.HasOne(o => o.Hotel).WithMany(h => h.Offers).HasForeignKey(o => o.HotelId);
    }
}