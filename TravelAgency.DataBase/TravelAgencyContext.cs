using Microsoft.EntityFrameworkCore;
using TravelAgency.Domain;
using TravelAgency.Domain.Audit;
using TravelAgency.Domain.Images;
using TravelAgency.Domain.Offers;
using TravelAgency.Domain.Packages;
using TravelAgency.Domain.Payments;
using TravelAgency.Domain.Reactions;
using TravelAgency.Domain.Services;
using TravelAgency.Domain.Users;

namespace TravelAgency.DataBase;

public class TravelAgencyContext : DbContext
{
    public TravelAgencyContext(DbContextOptions<TravelAgencyContext> options) : base(options)
    {
    }

    public DbSet<User> Users { get; set; } = null!;

    public DbSet<Tourist> Tourists { get; set; } = null!;

    public DbSet<Agency> Agencies { get; set; } = null!;

    public DbSet<UserAgency> UserAgencies { get; set; } = null!;

    public DbSet<Excursion> Excursions { get; set; } = null!;

    public DbSet<Hotel> Hotels { get; set; } = null!;

    public DbSet<Flight> Flights { get; set; } = null!;

    public DbSet<TouristPlace> TouristPlaces { get; set; } = null!;

    public DbSet<TouristActivity> TouristActivities { get; set; } = null!;

    public DbSet<City> Cities { get; set; } = null!;

    public DbSet<Country> Countries { get; set; } = null!;

    public DbSet<Offer> Offers { get; set; } = null!;

    public DbSet<HotelOffer> HotelOffers { get; set; } = null!;

    public DbSet<FlightOffer> FlightOffers { get; set; } = null!;

    public DbSet<ExcursionOffer> ExcursionOffers { get; set; } = null!;

    public DbSet<Facility> Facilities { get; set; } = null!;

    public DbSet<Package> Packages { get; set; } = null!;

    public DbSet<Reserve> Reserves { get; set; } = null!;

    public DbSet<ReserveTicket> ReserveTickets { get; set; } = null!;

    public DbSet<ReserveTourist> ReserveTourists { get; set; } = null!;

    public DbSet<Payment> Payments { get; set; } = null!;

    public DbSet<PaymentOnline> PaymentsOnline { get; set; } = null!;

    public DbSet<PaymentTicket> PaymentTickets { get; set; } = null!;

    public DbSet<Image> Images { get; set; } = null!;

    public DbSet<Reaction> Reactions { get; set; } = null!;

    public DbSet<UserIdentity> UserIdentities { get; set; } = null!;

    public DbSet<AuditEntry> AuditEntries { get; set; } = null!;

    public DbSet<Traveler> Travelers { get; set; } = null!;

    public DbSet<AgencyDocument> AgencyDocuments { get; set; } = null!;

    public DbSet<AgencyFee> AgencyFees { get; set; } = null!;

    public DbSet<ProcessedWebhookEvent> ProcessedWebhookEvents { get; set; } = null!;

    public DbSet<SavedPaymentMethod> SavedPaymentMethods { get; set; } = null!;

    public DbSet<AgencyFeePayment> AgencyFeePayments { get; set; } = null!;

    public DbSet<CommissionRate> CommissionRates { get; set; } = null!;

    public DbSet<LedgerEntry> LedgerEntries { get; set; } = null!;

    public DbSet<Settlement> Settlements { get; set; } = null!;

    public DbSet<AgencyPayoutAccount> AgencyPayoutAccounts { get; set; } = null!;


    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.ApplyConfigurationsFromAssembly(typeof(TravelAgencyContext).Assembly);
    }
}