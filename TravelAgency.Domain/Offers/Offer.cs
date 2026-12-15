using TravelAgency.Core;
using TravelAgency.Core.Enums;
using TravelAgency.Domain.Images;
using TravelAgency.Domain.Payments;
using TravelAgency.Domain.Reactions;
using TravelAgency.Domain.Services;

namespace TravelAgency.Domain.Offers;

public class Offer : Entity
{
    public Offer(string description, decimal price, string name, int availability, DateTimeOffset startDate,
        DateTimeOffset endDate,
        Guid agencyId, Guid imageId, OfferType type)
    {
        Description = description;
        Price = price;
        Name = name;
        Availability = availability;
        StartDate = startDate;
        EndDate = endDate;
        AgencyId = agencyId;
        ImageId = imageId;
        Type = type;
        Facilities = new List<Facility>();
        Reactions = new List<Reaction>();
        Reserves = new List<Reserve>();
    }

    public string Name { get; set; }

    public int Availability { get; set; }

    // the places already reserved (the sum of the quantities of its reserves), kept by the reserves
    // in the same transaction, so the availability is read without loading the reserves
    public int Reserved { get; set; }

    public Guid AgencyId { get; set; }

    public Agency Agency { get; set; } = null!;

    public string Description { get; set; }

    public decimal Price { get; set; }

    // ISO 4217 code of the price (Platform:Currency when it was created)
    public string Currency { get; set; } = "USD";

    public DateTimeOffset StartDate { get; set; }

    public DateTimeOffset EndDate { get; set; }

    public Image Image { get; set; } = null!;

    public Guid ImageId { get; set; }

    public OfferType Type { get; set; }

    public ICollection<Facility> Facilities { get; set; }

    public ICollection<Reaction> Reactions { get; set; }

    public ICollection<Reserve> Reserves { get; set; }
}