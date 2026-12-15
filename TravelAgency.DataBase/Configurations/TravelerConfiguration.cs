using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TravelAgency.DataBase.Core;
using TravelAgency.Domain.Users;

namespace TravelAgency.DataBase.Configurations;

public class TravelerConfiguration : EntityConfiguration<Traveler>
{
    public override void ConfigureEntity(EntityTypeBuilder<Traveler> builder)
    {
        builder.HasOne<Tourist>().WithMany().HasForeignKey(t => t.TouristId).OnDelete(DeleteBehavior.Cascade);
        builder.Property(t => t.Name).HasMaxLength(200);
        builder.Property(t => t.IdentityDocument).HasMaxLength(50);
        builder.Property(t => t.Nationality).HasMaxLength(100);
        // a person once per tourist
        builder.HasIndex(t => new { t.TouristId, t.IdentityDocument, t.Nationality }).IsUnique();
    }
}
