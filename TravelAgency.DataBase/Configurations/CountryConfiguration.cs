using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TravelAgency.DataBase.Catalogs;
using TravelAgency.DataBase.Core;
using TravelAgency.Domain;

namespace TravelAgency.DataBase.Configurations;

public class CountryConfiguration : EntityConfiguration<Country>
{
    public override void ConfigureEntity(EntityTypeBuilder<Country> builder)
    {
        builder.HasAlternateKey(c => c.Code);
        builder.Property(c => c.Code).HasMaxLength(2);
        builder.Property(c => c.Code3).HasMaxLength(3);
        builder.Property(c => c.NameEn).HasMaxLength(100);
        builder.Property(c => c.NameEs).HasMaxLength(100);
        builder.Property(c => c.Currency).HasMaxLength(3);

        // a change of the catalog (scripts/generate-countries.py) needs a new migration
        builder.HasData(CountryCatalog.Countries());
    }
}
