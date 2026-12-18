using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using TravelAgency.Core;
using TravelAgency.DataBase;
using TravelAgency.DataBase.Queries;
using TravelAgency.Domain.Offers;
using TravelAgency.Domain.Packages;
using TravelAgency.Domain.Payments;
using TravelAgency.Logic.Core;
using TravelAgency.Logic.Request;
using TravelAgency.Logic.Response;

namespace TravelAgency.Logic.Reserves;

public record ReservePeople(UserIdentityRequest Payer, List<UserIdentityRequest> Travelers);

public static class ReserveService
{
    // gives the places of a reserve back to its offers
    public static async Task ReleasePlaces(TravelAgencyContext context, Reserve reserve)
    {
        var ids = reserve.Offers.Select(o => o.Id).OrderBy(o => o).ToArray();
        await context.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE \"Offers\" SET \"Reserved\" = GREATEST(\"Reserved\" - {reserve.Quantity}, 0) WHERE \"Id\" = ANY({ids})");
    }
}

public abstract class ReserveService<T1, T2> : IReserveService<T1, T2> where T1 : Reserve where T2 : Payment
{
    protected readonly TravelAgencyContext Context;

    protected readonly ILogger Logger;

    protected readonly PlatformOptions Platform;

    public ReserveService(TravelAgencyContext context, ILogger logger, PlatformOptions platform)
    {
        Context = context;
        Logger = logger;
        Platform = platform;
    }

    public async Task<ApiResponse<ReserveResponse>> CreateReserve(ReserveRequest<T1, T2> request, UserBasic userBasic)
    {
        var resolved = await People(request, userBasic);
        if (!resolved.Ok) return resolved.ConvertApiResponse<ReserveResponse>();
        var (payer, people) = resolved.Value!;

        if (people.Count == 0)
            return new BadRequest<ReserveResponse>(Messages.ReserveNeedsPerson);

        if (!CheckUniqueIdentity(people))
            return new BadRequest<ReserveResponse>(Messages.RepeatedIdentities);

        // Everything below is one transaction: the payment, the identities and the reserve are saved
        // together or not at all.
        await using var transaction = await Context.Database.BeginTransactionAsync();

        var package = await Context.Packages
            .Include(x => x.FlightOffers)
            .Include(x => x.HotelOffers)
            .Include(x => x.ExcursionOffers)
            .FirstOrDefaultAsync(request.IsSingleOffer
                ? p => p.IsSingleOffer &&
                       (p.HotelOffers.Any(o => o.Id == request.Id) ||
                        p.ExcursionOffers.Any(o => o.Id == request.Id) ||
                        p.FlightOffers.Any(o => o.Id == request.Id))
                : p => p.Id == request.Id);
        if (package is null)
            return new NotFound<ReserveResponse>(Messages.PackageNotFound);

        if (!await CheckPermissions(userBasic, package))
            return new Forbidden<ReserveResponse>(Messages.NoPermission);

        // the package, its offers and their services must be active
        if (!await Context.Packages.Where(p => p.Id == package.Id).AnyAsync(Sellable.Package))
            return new BadRequest<ReserveResponse>(package.IsSingleOffer
                ? Messages.OfferNotAvailable
                : Messages.PackageNotAvailable);

        if (package.IsExpired(DateTimeOffset.UtcNow))
            return new BadRequest<ReserveResponse>(package.IsSingleOffer ? Messages.OfferExpired : Messages.PackageExpired);

        var travelDate = CheckTravelDate(request.TravelDate, package);
        if (!travelDate.Ok) return travelDate.ConvertApiResponse<ReserveResponse>();

        var offers = Offers(package).ToList();

        // The offers stay locked until the commit, so concurrent reserves of the same offers wait for
        // each other and every one sees the places reserved by the previous ones (in the order of the
        // ids, so two packages that share offers cannot deadlock).
        var offerIds = offers.Select(o => o.Id).ToArray();
        await Context.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT 1 FROM \"Offers\" WHERE \"Id\" = ANY({offerIds}) ORDER BY \"Id\" FOR UPDATE");

        if (!await TakePlaces(offers, people.Count))
        {
            Logger.LogInformation("Reserve of {People} people rejected: package {PackageId} has no availability",
                people.Count, package.Id);
            return new BadRequest<ReserveResponse>(Messages.NoAvailability);
        }

        // every person pays the package
        var price = package.CalculatePrice() * people.Count;

        var identity = await Helpers.ManageUserIdentity(new[] { payer }, Context);
        var payment = request.Payment(identity[0].Id, price, package.Currency);
        Context.Set<T2>().Add(payment);
        await Context.SaveChangesAsync();

        var reserve = request.Reserve(package.Id, payment.Id, userBasic.Id, people.Count);
        reserve.Price = price;
        reserve.TravelDate = request.TravelDate?.ToUniversalTime();
        reserve.StartsAt = reserve.TravelDate ?? package.StartDate();
        // the policy of its agency now, kept with the reserve (#15)
        var agencyId = offers[0].AgencyId;
        reserve.CancellationPolicy = await Context.Agencies.Where(a => a.Id == agencyId)
            .Select(a => a.CancellationPolicy).FirstOrDefaultAsync() ?? Platform.DefaultCancellationPolicy();
        foreach (var offer in offers)
            reserve.Offers.Add(offer);

        var identities = await Helpers.ManageUserIdentity(people, Context);
        reserve.UserIdentities = identities;

        Context.Set<T1>().Add(reserve);
        await Context.SaveChangesAsync();

        // the online ones create their payment in Stripe: if it fails, nothing is saved
        var created = await Created(reserve, payment, request, userBasic);
        if (!created.Ok) return created;
        await Context.SaveChangesAsync();

        await transaction.CommitAsync();

        Logger.LogInformation(
            "Reserve {ReserveId} of package {PackageId}: {People} people, {Price} {Currency} by user {UserId}, {Status}",
            reserve.Id, package.Id, people.Count, price, package.Currency, userBasic.Id, reserve.Status);

        return created;
    }

    // after saving the reserve and its payment, in the same transaction: a counter sale is paid already
    internal virtual Task<ApiResponse<ReserveResponse>> Created(T1 reserve, T2 payment,
        ReserveRequest<T1, T2> request, UserBasic user) =>
        Task.FromResult(new ApiResponse<ReserveResponse>(Response(reserve, payment)));

    internal static ReserveResponse Response(Reserve reserve, Payment payment, string? clientSecret = null) => new()
    {
        Id = reserve.Id, Status = reserve.Status, Amount = payment.Price, Currency = payment.Currency,
        ClientSecret = clientSecret, ExpiresAt = reserve.ExpiresAt, PaymentStatus = payment.Status
    };

    // the tourist chooses the date of the trip of a package without dates, within its sale; the dates
    // of the other packages are the ones of their offers
    internal static ApiResponse CheckTravelDate(DateTimeOffset? travelDate, Package package)
    {
        if (package.HasDates())
            return travelDate is null
                ? new ApiResponse()
                : new BadRequest(Messages.TravelDateNotAllowed);

        if (travelDate is null)
            return new BadRequest(Messages.TravelDateRequired);

        return travelDate > package.SaleUntil()
            ? new BadRequest(Messages.TravelDateAfterSale)
            : new ApiResponse();
    }

    // who pays and who travels: the ones of the request by default
    internal virtual Task<ApiResponse<ReservePeople>> People(ReserveRequest<T1, T2> request, UserBasic user) =>
        Task.FromResult(new ApiResponse<ReservePeople>(
            new ReservePeople(request.UserIdentity!, request.UserIdentities.ToList())));

    private bool CheckUniqueIdentity(ICollection<UserIdentityRequest> identityRequests) =>
        identityRequests.Select(x => new { x.Name, x.NationalityCode, x.IdentityDocument }).Distinct().Count() ==
        identityRequests.Count;

    // Reads the places reserved after the lock (the offers of the package were loaded before it) and,
    // if they all fit, reserves them.
    private async Task<bool> TakePlaces(ICollection<Offer> offers, int quantity)
    {
        var ids = offers.Select(o => o.Id).ToArray();
        var reserved = await Context.Offers.AsNoTracking().Where(o => ids.Contains(o.Id))
            .ToDictionaryAsync(o => o.Id, o => o.Reserved);

        if (offers.Any(o => reserved[o.Id] + quantity > o.Availability)) return false;

        foreach (var offer in offers)
            offer.Reserved = reserved[offer.Id] + quantity;

        return true;
    }

    internal static IEnumerable<Offer> Offers(Package package) =>
        package.HotelOffers.Cast<Offer>().Concat(package.FlightOffers).Concat(package.ExcursionOffers);

    internal abstract Task<bool> CheckPermissions(UserBasic user, Package package);
}