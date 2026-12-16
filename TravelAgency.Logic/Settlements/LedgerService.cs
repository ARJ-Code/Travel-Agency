using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using TravelAgency.Core;
using TravelAgency.DataBase;
using TravelAgency.Domain;
using TravelAgency.Domain.Payments;
using TravelAgency.Logic.Reserves;

namespace TravelAgency.Logic.Settlements;

// The balance of each agency with the platform (#16): every confirmed sale and every refund adds a
// movement with the commission of the platform. The movements are added to the context of the caller,
// which saves them with the sale or the refund.
public interface ILedger
{
    // the current commission of a kind (CommissionKinds), in percent
    Task<decimal> Rate(string kind);

    Task Sale(Reserve reserve, Payment payment, bool online);
}

public class LedgerService : ILedger, IReserveCancellationListener
{
    private readonly TravelAgencyContext _context;
    private readonly PlatformOptions _platform;
    private readonly ILogger<LedgerService> _logger;

    public LedgerService(TravelAgencyContext context, IOptions<PlatformOptions> platform, ILogger<LedgerService> logger)
    {
        _context = context;
        _platform = platform.Value;
        _logger = logger;
    }

    public async Task<decimal> Rate(string kind) =>
        await _context.CommissionRates.AsNoTracking().Where(r => r.Kind == kind)
            .OrderByDescending(r => r.From).Select(r => (decimal?)r.Rate).FirstOrDefaultAsync()
        ?? (kind == CommissionKinds.Online ? _platform.OnlineCommissionRate : _platform.CounterCommissionRate);

    public async Task Sale(Reserve reserve, Payment payment, bool online)
    {
        var agencyId = await AgencyOf(reserve);
        if (agencyId is null) return;

        var rate = await Rate(online ? CommissionKinds.Online : CommissionKinds.Counter);
        var price = reserve.Price > 0 ? reserve.Price : payment.Price;
        var commission = Money.Round(price * rate / 100);
        var entry = new LedgerEntry(agencyId.Value, online ? LedgerEntryTypes.OnlineSale : LedgerEntryTypes.CounterSale,
            price, rate, commission, online ? price - commission : -commission, payment.Currency)
        {
            ReserveId = reserve.Id
        };
        _context.LedgerEntries.Add(entry);
        _logger.LogInformation("Sale of reserve {ReserveId} for agency {AgencyId}: commission {Commission} {Currency}",
            reserve.Id, agencyId, commission, payment.Currency);
    }

    // a refund gives back the commission of the part refunded, at the rate of the sale
    public async Task Cancelled(Reserve reserve, Payment payment, decimal refund)
    {
        if (refund <= 0) return;

        var sale = await _context.LedgerEntries.AsNoTracking()
            .Where(e => e.ReserveId == reserve.Id &&
                        (e.Type == LedgerEntryTypes.OnlineSale || e.Type == LedgerEntryTypes.CounterSale))
            .FirstOrDefaultAsync();
        // sold before the commissions (#16)
        if (sale is null) return;

        var commission = Money.Round(refund * sale.CommissionRate / 100);
        var net = sale.Type == LedgerEntryTypes.OnlineSale ? -(refund - commission) : commission;
        _context.LedgerEntries.Add(new LedgerEntry(sale.AgencyId, LedgerEntryTypes.Refund, refund, sale.CommissionRate,
            -commission, net, payment.Currency)
        {
            ReserveId = reserve.Id, SaleType = sale.Type
        });
    }

    private async Task<Guid?> AgencyOf(Reserve reserve)
    {
        if (reserve.Offers is { Count: > 0 }) return reserve.Offers.First().AgencyId;

        return await _context.Reserves.Where(r => r.Id == reserve.Id)
            .SelectMany(r => r.Offers).Select(o => (Guid?)o.AgencyId).FirstOrDefaultAsync();
    }
}
