using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using TravelAgency.Core;
using TravelAgency.DataBase;
using TravelAgency.Domain.Packages;
using TravelAgency.Domain.Payments;
using TravelAgency.Logic.Request;

namespace TravelAgency.Logic.Reserves;

public class ReserveTouristService : ReserveService<ReserveTourist, PaymentOnline>
{
    public ReserveTouristService(TravelAgencyContext context, ILogger<ReserveTouristService> logger) : base(context, logger)
    {
    }

    internal override Task<bool> CheckPermissions(UserBasic user, Package _)
    {
        return Task.FromResult(user.Role == Roles.Tourist);
    }

    // the saved travelers of the tourist travel too (a copy of their data), and the tourist pays unless
    // the request says who
    internal override async Task<ApiResponse<ReservePeople>> People(
        ReserveRequest<ReserveTourist, PaymentOnline> request, UserBasic user)
    {
        var ids = (request as ReserveTouristRequest)?.TravelerIds ?? [];
        if (ids.Distinct().Count() != ids.Count)
            return new BadRequest<ReservePeople>(Messages.RepeatedIdentities);

        var travelers = await Context.Travelers.AsNoTracking()
            .Where(t => t.TouristId == user.Id && ids.Contains(t.Id))
            .Select(t => new UserIdentityRequest
            {
                Name = t.Name, IdentityDocument = t.IdentityDocument, Nationality = t.Nationality
            })
            .ToListAsync();
        if (travelers.Count != ids.Count) return new NotFound<ReservePeople>(Messages.TravelerNotFound);

        var payer = request.UserIdentity ?? await Context.Tourists.AsNoTracking().Where(t => t.Id == user.Id)
            .Select(t => new UserIdentityRequest
            {
                Name = t.UserIdentity.Name, IdentityDocument = t.UserIdentity.IdentityDocument,
                Nationality = t.UserIdentity.Nationality
            })
            .FirstAsync();

        return new ApiResponse<ReservePeople>(new ReservePeople(payer, (request.UserIdentities ?? []).Concat(travelers).ToList()));
    }
}
