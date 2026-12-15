using TravelAgency.Core;
using TravelAgency.Domain.Images;

namespace TravelAgency.Domain.Services;

public class TouristActivity : Entity, IActivatable
{
    public TouristActivity(string name, string description, Guid imageId)
    {
        Name = name;
        Description = description;
        ImageId = imageId;
    }

    public string Name { get; set; }

    public string Description { get; set; }

    public Image Image { get; set; } = null!;

    public Guid ImageId { get; set; }

    public ICollection<Excursion> Excursions { get; set; } = null!;

    public bool IsActive { get; set; } = true;
}