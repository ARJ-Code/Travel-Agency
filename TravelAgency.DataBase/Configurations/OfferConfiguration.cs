using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TravelAgency.DataBase.Core;
using TravelAgency.Domain.Offers;

namespace TravelAgency.DataBase.Configurations;

public class OfferConfiguration : EntityConfiguration<Offer>
{
    public override void ConfigureEntity(EntityTypeBuilder<Offer> builder)
    {
        builder.HasIndex(x => x.Name).IsUnique();
        builder.HasOne(o => o.Image).WithMany().HasForeignKey(o => o.ImageId);
        builder.HasOne(o => o.Agency).WithMany().HasForeignKey(o => o.AgencyId);
        builder.HasMany(o => o.Facilities).WithMany(f => f.Offers);
        builder.Property(o => o.Price).HasPrecision(18, 2);
        builder.Property(o => o.Currency).HasMaxLength(3).IsFixedLength();
    }
}