using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using TravelAgency.Core;
using TravelAgency.DataBase;
using TravelAgency.Domain.Offers;
using TravelAgency.Domain.Packages;
using TravelAgency.Domain.Payments;
using TravelAgency.Logic.Core;
using TravelAgency.Logic.Request;
using TravelAgency.Logic.Response;

namespace TravelAgency.Logic.Reserves;

public abstract class ReserveService<T1, T2> : IReserveService<T1, T2> where T1 : Reserve where T2 : Payment
{
    protected readonly TravelAgencyContext Context;

    protected readonly ILogger Logger;

    public ReserveService(TravelAgencyContext context, ILogger logger)
    {
        Context = context;
        Logger = logger;
    }

    public async Task<ApiResponse<IdResponse>> CreateReserve(ReserveRequest<T1, T2> request, UserBasic userBasic)
    {
        if (request.UserIdentities.Count == 0)
            return new BadRequest<IdResponse>("A reserve must have at least one person");

        if (!CheckUniqueIdentity(request.UserIdentities))
            return new BadRequest<IdResponse>("There are repeated identities");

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
            return new NotFound<IdResponse>("Package not found");

        if (!await CheckPermissions(userBasic, package))
            return new Forbidden<IdResponse>("You don't have permissions");

        if (!Helpers.ValidDate(package.StartDate()))
            return new BadRequest<IdResponse>($"The {(package.IsSingleOffer ? "offer" : "package")} has expired");

        var offers = Offers(package).ToList();

        // The offers stay locked until the commit, so concurrent reserves of the same offers wait for
        // each other and every one sees the places taken by the previous ones (in the order of the
        // ids, so two packages that share offers cannot deadlock).
        var offerIds = offers.Select(o => o.Id).ToArray();
        await Context.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT 1 FROM \"Offers\" WHERE \"Id\" = ANY({offerIds}) ORDER BY \"Id\" FOR UPDATE");

        if (!await CheckAvailability(offers, request.UserIdentities.Count))
        {
            Logger.LogInformation("Reserve of {People} people rejected: package {PackageId} has no availability",
                request.UserIdentities.Count, package.Id);
            return new BadRequest<IdResponse>("There is no availability for this package");
        }

        var price = package.Price();

        var identity = await Helpers.ManageUserIdentity(new[] { request.UserIdentity }, Context);
        var payment = request.Payment(identity[0].Id, price);
        Context.Set<T2>().Add(payment);
        await Context.SaveChangesAsync();

        var reserve = request.Reserve(package.Id, payment.Id, userBasic.Id, request.UserIdentities.Count);
        foreach (var offer in offers)
            reserve.Offers.Add(offer);

        var identities = await Helpers.ManageUserIdentity(request.UserIdentities, Context);
        reserve.UserIdentities = identities;

        Context.Set<T1>().Add(reserve);
        await Context.SaveChangesAsync();

        await transaction.CommitAsync();

        Logger.LogInformation("Reserve {ReserveId} of package {PackageId}: {People} people, {Price} paid by user {UserId}",
            reserve.Id, package.Id, request.UserIdentities.Count, price, userBasic.Id);

        return new ApiResponse<IdResponse>(new IdResponse { Id = reserve.Id });
    }

    private bool CheckUniqueIdentity(ICollection<UserIdentityRequest> identityRequests) =>
        identityRequests.Select(x => new { x.Name, x.Nationality, x.IdentityDocument }).Distinct().Count() ==
        identityRequests.Count;

    // the places taken are counted in the database (one query for every offer of the package), not
    // from reserves loaded before the lock
    private async Task<bool> CheckAvailability(ICollection<Offer> offers, int quantity)
    {
        var ids = offers.Select(o => o.Id).ToArray();
        var taken = await Context.Reserves
            .SelectMany(r => r.Offers.Where(o => ids.Contains(o.Id)), (r, o) => new { OfferId = o.Id, r.Quantity })
            .GroupBy(x => x.OfferId)
            .Select(g => new { OfferId = g.Key, Taken = g.Sum(x => x.Quantity) })
            .ToDictionaryAsync(x => x.OfferId, x => x.Taken);

        return offers.All(o => taken.GetValueOrDefault(o.Id) + quantity <= o.Availability);
    }

    private static IEnumerable<Offer> Offers(Package package) =>
        package.HotelOffers.Cast<Offer>().Concat(package.FlightOffers).Concat(package.ExcursionOffers);

    internal abstract Task<bool> CheckPermissions(UserBasic user, Package package);
}