using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Newtonsoft.Json;
using TravelAgency.Core.Enums;
using TravelAgency.DataBase.Core;
using TravelAgency.Domain.Offers;

namespace TravelAgency.DataBase.Configurations;

public class FlightOfferConfiguration : EntityConfiguration<FlightOffer>
{
    protected override bool ConfigureKey => false;

    public override void ConfigureEntity(EntityTypeBuilder<FlightOffer> builder)
    {
        builder.HasMany(o => o.Packages).WithMany(p => p.FlightOffers);
        builder.HasOne(o => o.Flight).WithMany(f => f.Offers).HasForeignKey(o => o.FlightId);
    }
}