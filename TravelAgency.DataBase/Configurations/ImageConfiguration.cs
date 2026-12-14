using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TravelAgency.DataBase.Core;
using TravelAgency.Domain.Images;

namespace TravelAgency.DataBase.Configurations;

public class ImageConfiguration : EntityConfiguration<Image>
{
    public override void ConfigureEntity(EntityTypeBuilder<Image> builder)
    {
        builder.HasIndex(i => i.Url).IsUnique();
    }
}