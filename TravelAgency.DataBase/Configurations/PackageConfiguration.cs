using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TravelAgency.DataBase.Core;
using TravelAgency.Domain.Packages;

namespace TravelAgency.DataBase.Configurations;

public class PackageConfiguration : EntityConfiguration<Package>
{
    public override void ConfigureEntity(EntityTypeBuilder<Package> builder)
    {
        builder.HasIndex(x => x.Name).IsUnique();
        builder.HasOne(x => x.SingleOffer).WithOne().HasForeignKey<Package>(x => x.SingleOfferId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.Property(x => x.Discount).HasPrecision(5, 2);
        builder.Property(x => x.Price).HasPrecision(18, 2);
        builder.Property(x => x.Currency).HasMaxLength(3).IsFixedLength();
    }
}