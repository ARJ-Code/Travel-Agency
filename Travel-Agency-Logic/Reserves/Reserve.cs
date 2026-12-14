using Microsoft.EntityFrameworkCore;
using Travel_Agency_Core;
using Travel_Agency_DataBase;
using Travel_Agency_Domain.Offers;
using Travel_Agency_Domain.Packages;
using Travel_Agency_Domain.Payments;
using Travel_Agency_Logic.Core;
using Travel_Agency_Logic.Request;
using Travel_Agency_Logic.Response;

namespace Travel_Agency_Logic.Reserves;

public abstract class ReserveService<T1, T2> : IReserveService<T1, T2> where T1 : Reserve where T2 : Payment
{
    protected readonly TravelAgencyContext Context;

    public ReserveService(TravelAgencyContext context)
    {
        Context = context;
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
            return new Unauthorized<IdResponse>("You don't have permissions");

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
            return new BadRequest<IdResponse>("There is no availability for this package");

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

        return new ApiResponse<IdResponse>(new IdResponse { Id = reserve.Id });
    }

    private bool CheckUniqueIdentity(ICollection<UserIdentityRequest> identityRequests) =>
        identityRequests.Select(x => new { x.Name, x.Nationality, x.IdentityDocument }).Distinct().Count() ==
        identityRequests.Count;

    // the places taken are counted in the database, not from reserves loaded before the lock
    private async Task<bool> CheckAvailability(IEnumerable<Offer> offers, int cant)
    {
        foreach (var offer in offers)
        {
            var taken = await Context.Reserves.Where(r => r.Offers.Any(o => o.Id == offer.Id)).SumAsync(r => r.Cant);
            if (taken + cant > offer.Availability) return false;
        }

        return true;
    }

    private static IEnumerable<Offer> Offers(Package package) =>
        package.HotelOffers.Cast<Offer>().Concat(package.FlightOffers).Concat(package.ExcursionOffers);

    internal abstract Task<bool> CheckPermissions(UserBasic user, Package package);
}