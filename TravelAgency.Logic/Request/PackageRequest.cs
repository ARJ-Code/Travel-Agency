using TravelAgency.Domain.Packages;

namespace TravelAgency.Logic.Request;

public class PackageRequest
{
    public string Name { get; set; } = null!;

    public decimal Discount { get; set; }

    public string Description { get; set; } = null!;

    public ICollection<Guid> HotelOffers { get; set; } = null!;
    public ICollection<Guid> ExcursionOffers { get; set; } = null!;
    public ICollection<Guid> FlightOffers { get; set; } = null!;

    public Package Package(Package? package = null)
    {
        package ??= new Package(Name, Description,  Discount);
        package.Name = Name;
        package.Description = Description;
        package.Discount = Discount;

        return package;
    }
}