using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TravelAgency.DataBase.Core;
using TravelAgency.Domain.Services;

namespace TravelAgency.DataBase.Configurations;

public class ExcursionConfiguration : EntityConfiguration<Excursion>
{
    public override void ConfigureEntity(EntityTypeBuilder<Excursion> builder)
    {
        builder.HasIndex(x => x.Name).IsUnique();
        builder.HasMany(e => e.Places).WithMany(p => p.Excursions);
        builder.HasMany(e => e.Activities).WithMany(t => t.Excursions);
        builder.HasMany(e => e.Hotels).WithMany(h => h.OverNightExcursions);
        builder.HasOne(e => e.Image).WithMany().HasForeignKey(e => e.ImageId);
    }
}