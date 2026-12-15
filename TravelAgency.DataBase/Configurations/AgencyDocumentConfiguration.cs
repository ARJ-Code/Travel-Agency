using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TravelAgency.DataBase.Core;
using TravelAgency.Domain;

namespace TravelAgency.DataBase.Configurations;

public class AgencyDocumentConfiguration : EntityConfiguration<AgencyDocument>
{
    public override void ConfigureEntity(EntityTypeBuilder<AgencyDocument> builder)
    {
        builder.Property(d => d.Type).HasMaxLength(50);
        builder.Property(d => d.Name).HasMaxLength(255);
        builder.Property(d => d.Url).HasMaxLength(1000);
        builder.HasOne(d => d.Agency).WithMany(a => a.Documents).HasForeignKey(d => d.AgencyId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
