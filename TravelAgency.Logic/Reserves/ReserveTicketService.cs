using Microsoft.Extensions.Logging;
using TravelAgency.Core;
using TravelAgency.DataBase;
using TravelAgency.Domain.Packages;
using TravelAgency.Domain.Payments;

namespace TravelAgency.Logic.Reserves;

public class ReserveTicketService : ReserveService<ReserveTicket, PaymentTicket>
{
    private readonly Settlements.ILedger _ledger;

    public ReserveTicketService(TravelAgencyContext context, ILogger<ReserveTicketService> logger,
        Microsoft.Extensions.Options.IOptions<PlatformOptions> platform, Settlements.ILedger ledger)
        : base(context, logger, platform.Value)
    {
        _ledger = ledger;
    }

    // a counter sale owes the platform its commission (#16)
    internal override async Task<ApiResponse<Response.ReserveResponse>> Created(ReserveTicket reserve, PaymentTicket payment,
        Request.ReserveRequest<ReserveTicket, PaymentTicket> request, UserBasic user)
    {
        await _ledger.Sale(reserve, payment, online: false);
        return new ApiResponse<Response.ReserveResponse>(Response(reserve, payment));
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