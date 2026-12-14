using Microsoft.Extensions.Logging;
using TravelAgency.Core;
using TravelAgency.DataBase;
using TravelAgency.Domain.Packages;
using TravelAgency.Domain.Payments;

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
}