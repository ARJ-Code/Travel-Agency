using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Travel_Agency_DataBase.Core;
using Travel_Agency_Domain.Packages;

namespace Travel_Agency_DataBase.Configurations;

public class PackageConfiguration : EntityConfiguration<Package>
{
    public override void ConfigureEntity(EntityTypeBuilder<Package> builder)
    {
        builder.HasIndex(x => x.Name).IsUnique();
        builder.HasOne(x => x.SingleOffer).WithOne().HasForeignKey<Package>(x => x.SingleOfferId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}