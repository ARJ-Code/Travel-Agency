using Microsoft.Extensions.Logging;
using TravelAgency.Core;
using TravelAgency.DataBase;
using TravelAgency.Domain.Packages;
using TravelAgency.Domain.Payments;

namespace TravelAgency.Logic.Reserves;

public class ReserveTicketService : ReserveService<ReserveTicket, PaymentTicket>
{
    public ReserveTicketService(TravelAgencyContext context, ILogger<ReserveTicketService> logger,
        Microsoft.Extensions.Options.IOptions<PlatformOptions> platform) : base(context, logger, platform.Value)
    {
    }

    internal override async Task<bool> CheckPermissions(UserBasic user, Package package)
    {
        if (!(user.Role == Roles.EmployeeAgency || user.Role == Roles.ManagerAgency || user.Role == Roles.AdminAgency))
            return false;

        var agency = await Context.UserAgencies.FindAsync(user.Id);
        if (agency is null) return false;

        return Packages.PackageService.PackageAgencyId(package) == agency.AgencyId;
    }
}