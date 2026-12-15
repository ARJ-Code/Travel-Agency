using TravelAgency.Core;
using TravelAgency.Core.Enums;
using TravelAgency.Domain.Offers;

namespace TravelAgency.Domain.Services;

public class Facility : Entity, IActivatable
{
    public string Name { get; set; }

    public FacilityType Type { get; set; }

    public Facility(string name, FacilityType type)
    {
        this.Name = name;
        this.Type = type;
    }

    public ICollection<Offer> Offers { get; set; } = null!;

    public bool IsActive { get; set; } = true;
}