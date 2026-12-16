using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using TravelAgency.Core;
using TravelAgency.DataBase;
using TravelAgency.Domain.Payments;

namespace TravelAgency.Logic.Documents;

// A file to download
public record FileDocument(byte[] Content, string FileName, string ContentType = "application/pdf");

public class TicketCheckRequest
{
    public string Token { get; set; } = "";

    // mark it as used (the people entered)
    public bool CheckIn { get; set; }
}

public class TicketCheckResponse
{
    public bool Valid { get; set; }

    // why it is not valid
    public string? Reason { get; set; }

    public Guid ReserveId { get; set; }

    public string Status { get; set; } = "";

    public string Package { get; set; } = "";

    public DateTimeOffset? StartsAt { get; set; }

    public List<string> People { get; set; } = [];

    public DateTimeOffset? CheckedInAt { get; set; }
}

public record TicketTokenResponse(Guid ReserveId, string Token);

public interface IDocumentService
{
    // the receipt of a reserve, for its tourist and its agency
    Task<ApiResponse<FileDocument>> ReserveReceipt(Guid id, UserBasic user);

    // the ticket of a confirmed reserve, with the QR of its token
    Task<ApiResponse<FileDocument>> Ticket(Guid id, UserBasic user);

    Task<ApiResponse<TicketTokenResponse>> TicketToken(Guid id, UserBasic user);

    // the users of the agency of the reserve check a ticket (and mark it used)
    Task<ApiResponse<TicketCheckResponse>> Check(TicketCheckRequest request, UserBasic user);

    Task<ApiResponse<FileDocument>> FeeReceipt(UserBasic user);

    Task<ApiResponse<FileDocument>> SettlementReceipt(Guid id, UserBasic user);
}

// The receipts (PDF) of reserves, registration fees and settlements, and the tickets with a QR code (#18)
public class DocumentService : IDocumentService
{
    private readonly TravelAgencyContext _context;
    private readonly TicketToken _tokens;
    private readonly TimeProvider _time;
    private readonly ILogger<DocumentService> _logger;

    public DocumentService(TravelAgencyContext context, TicketToken tokens, TimeProvider time,
        ILogger<DocumentService> logger)
    {
        _context = context;
        _tokens = tokens;
        _time = time;
        _logger = logger;
    }

    private record ReserveData(Reserve Reserve, Payment Payment, string Package, string Agency, Guid AgencyId,
        List<(string Name, DateTimeOffset? Start, DateTimeOffset? End)> Offers, List<string> People);

    private async Task<ReserveData?> Load(Guid id)
    {
        var reserve = await _context.Reserves.AsNoTracking().Include(r => r.Package).Include(r => r.UserIdentities)
            .Include(r => r.Offers).ThenInclude(o => o.Agency).FirstOrDefaultAsync(r => r.Id == id);
        if (reserve is null || reserve.Offers.Count == 0) return null;

        var payment = await _context.Payments.AsNoTracking().FirstAsync(p => p.Id == reserve.PaymentId);
        var agency = reserve.Offers.First().Agency;
        return new ReserveData(reserve, payment, reserve.Package.Name, agency.Name, agency.Id,
            reserve.Offers.Select(o => (o.Name, o.StartDate, o.EndDate)).ToList(),
            reserve.UserIdentities.Select(p => p.Name).ToList());
    }

    // its tourist, or the users of its agency
    private async Task<bool> CanSee(ReserveData data, UserBasic user)
    {
        if (user.Role == Roles.Tourist) return data.Reserve.UserId == user.Id && data.Reserve is ReserveTourist;
        if (!Roles.IsAgency(user.Role)) return false;
        return await AgencyOf(user) == data.AgencyId;
    }

    private Task<Guid?> AgencyOf(UserBasic user) =>
        _context.UserAgencies.Where(u => u.Id == user.Id).Select(u => (Guid?)u.AgencyId).FirstOrDefaultAsync();

    public async Task<ApiResponse<FileDocument>> ReserveReceipt(Guid id, UserBasic user)
    {
        var data = await Load(id);
        if (data is null || !await CanSee(data, user)) return new NotFound<FileDocument>(Messages.ReserveNotFound);
        if (data.Reserve.Status is ReserveStatus.PendingPayment or ReserveStatus.Expired)
            return new BadRequest<FileDocument>(Messages.ReserveNotConfirmed);

        var payment = data.Payment;
        var paymentRows = new List<(string, string)>
        {
            (Messages.PdfAmount, Amount(payment.Price, payment.Currency)),
            (Messages.PdfMethod, payment.Provider == PaymentProviders.Stripe ? Messages.PdfOnline : Messages.PdfCounter),
            (Messages.PdfStatus, payment.Status),
            (Messages.PdfPaidAt, Date(payment.PaidAt))
        };
        if (payment.RefundedAmount > 0) paymentRows.Add((Messages.PdfRefunded, Amount(payment.RefundedAmount, payment.Currency)));

        var pdf = Pdf.Document(Messages.PdfReceipt, data.Agency, Sections(data, paymentRows), footer: data.Reserve.Id.ToString());
        return new ApiResponse<FileDocument>(new FileDocument(pdf, $"receipt-{Short(data.Reserve.Id)}.pdf"));
    }

    public async Task<ApiResponse<FileDocument>> Ticket(Guid id, UserBasic user)
    {
        var data = await Load(id);
        if (data is null || !await CanSee(data, user)) return new NotFound<FileDocument>(Messages.ReserveNotFound);
        if (data.Reserve.Status != ReserveStatus.Confirmed) return new BadRequest<FileDocument>(Messages.ReserveNotConfirmed);

        var pdf = Pdf.Document(Messages.PdfTicket, data.Agency, Sections(data, null), _tokens.Create(id),
            Messages.PdfShowTicket);
        return new ApiResponse<FileDocument>(new FileDocument(pdf, $"ticket-{Short(id)}.pdf"));
    }

    public async Task<ApiResponse<TicketTokenResponse>> TicketToken(Guid id, UserBasic user)
    {
        var data = await Load(id);
        if (data is null || !await CanSee(data, user)) return new NotFound<TicketTokenResponse>(Messages.ReserveNotFound);
        if (data.Reserve.Status != ReserveStatus.Confirmed) return new BadRequest<TicketTokenResponse>(Messages.ReserveNotConfirmed);

        return new ApiResponse<TicketTokenResponse>(new TicketTokenResponse(id, _tokens.Create(id)));
    }

    public async Task<ApiResponse<TicketCheckResponse>> Check(TicketCheckRequest request, UserBasic user)
    {
        var id = _tokens.Read(request.Token);
        if (id is null) return new BadRequest<TicketCheckResponse>(Messages.TicketInvalid);

        var data = await Load(id.Value);
        // a ticket of another agency is not theirs to check
        if (data is null || !Roles.IsAgency(user.Role) || await AgencyOf(user) != data.AgencyId)
            return new NotFound<TicketCheckResponse>(Messages.TicketInvalid);

        var reserve = data.Reserve;
        var now = _time.GetUtcNow();
        var end = data.Offers.Max(o => o.End) ?? reserve.TravelDate?.AddDays(1);
        var reason = reserve.Status != ReserveStatus.Confirmed ? Messages.TicketCancelled
            : end is not null && now > end ? Messages.TicketTripEnded
            : request.CheckIn && reserve.CheckedInAt is not null ? Messages.TicketAlreadyUsed
            : null;

        var checkedInAt = reserve.CheckedInAt;
        if (reason is null && request.CheckIn)
        {
            checkedInAt = now;
            await _context.Reserves.Where(r => r.Id == reserve.Id && r.CheckedInAt == null)
                .ExecuteUpdateAsync(r => r.SetProperty(x => x.CheckedInAt, now));
            _logger.LogInformation("Ticket of reserve {ReserveId} checked in by user {UserId}", reserve.Id, user.Id);
        }

        return new ApiResponse<TicketCheckResponse>(new TicketCheckResponse
        {
            Valid = reason is null, Reason = reason, ReserveId = reserve.Id, Status = reserve.Status,
            Package = data.Package, StartsAt = reserve.StartsAt, People = data.People, CheckedInAt = checkedInAt
        });
    }

    public async Task<ApiResponse<FileDocument>> FeeReceipt(UserBasic user)
    {
        var agencyId = await AgencyOf(user);
        var fee = await _context.AgencyFeePayments.AsNoTracking().Include(p => p.Agency)
            .Where(p => p.AgencyId == agencyId && p.Status == PaymentStatus.Completed)
            .OrderByDescending(p => p.PaidAt).FirstOrDefaultAsync();
        if (fee is null) return new NotFound<FileDocument>(Messages.FeeNotPaid);

        var pdf = Pdf.Document(Messages.PdfFeeReceipt, fee.Agency.Name,
        [
            new Pdf.Section(Messages.PdfPayment,
            [
                (Messages.PdfAgency, $"{fee.Agency.LegalName} ({fee.Agency.TaxId})"),
                (Messages.PdfAmount, Amount(fee.Amount, fee.Currency)),
                (Messages.PdfMethod, Messages.PdfOnline),
                (Messages.PdfPaidAt, Date(fee.PaidAt))
            ])
        ], footer: fee.Id.ToString());
        return new ApiResponse<FileDocument>(new FileDocument(pdf, "registration-fee.pdf"));
    }

    public async Task<ApiResponse<FileDocument>> SettlementReceipt(Guid id, UserBasic user)
    {
        var settlement = await _context.Settlements.AsNoTracking().Include(s => s.Agency).FirstOrDefaultAsync(s => s.Id == id);
        var allowed = settlement is not null && (user.Role is Roles.AdminApp or Roles.EmployeeApp ||
                                                 user.Role is Roles.AdminAgency or Roles.ManagerAgency &&
                                                 await AgencyOf(user) == settlement.AgencyId);
        if (!allowed) return new NotFound<FileDocument>(Messages.SettlementNotFound);

        var rows = new List<(string, string)>
        {
            (Messages.PdfAgency, $"{settlement!.Agency.LegalName} ({settlement.Agency.TaxId})"),
            (Messages.PdfAmount, Amount(settlement.Amount, settlement.Currency)),
            (Messages.PdfUntil, Date(settlement.Until)),
            (Messages.PdfStatus, settlement.Status),
            (Messages.PdfPaidAt, Date(settlement.PaidAt))
        };
        if (settlement.TransferReference is not null) rows.Add((Messages.PdfReference, settlement.TransferReference));
        if (settlement.PayoutAccountNumber is not null)
            rows.Add((Messages.PdfAccount, $"{settlement.PayoutBank} · {settlement.PayoutAccountNumber}"));

        var pdf = Pdf.Document(Messages.PdfSettlementReceipt, settlement.Agency.Name,
            [new Pdf.Section(Messages.PdfSettlement, rows)], footer: settlement.Id.ToString());
        return new ApiResponse<FileDocument>(new FileDocument(pdf, $"settlement-{Short(id)}.pdf"));
    }

    private static IEnumerable<Pdf.Section> Sections(ReserveData data, List<(string, string)>? payment)
    {
        var reserve = data.Reserve;
        yield return new Pdf.Section(Messages.PdfReserve,
        [
            (Messages.PdfNumber, Short(reserve.Id)),
            (Messages.PdfPackage, data.Package),
            (Messages.PdfStatus, reserve.Status),
            (Messages.PdfDate, Date(reserve.CreatedAt)),
            (Messages.PdfStarts, Date(reserve.StartsAt))
        ]);
        yield return new Pdf.Section(Messages.PdfOffers,
            data.Offers.Select(o => (o.Name, o.Start is null ? Date(reserve.TravelDate) : $"{Date(o.Start)} – {Date(o.End)}")).ToList());
        yield return new Pdf.Section(Messages.PdfTravelers, data.People.Select((p, i) => ($"{i + 1}", p)).ToList());
        if (payment is not null) yield return new Pdf.Section(Messages.PdfPayment, payment);
    }

    private static string Short(Guid id) => id.ToString("N")[..8].ToUpperInvariant();

    private static string Amount(decimal amount, string currency) =>
        $"{amount.ToString("N2", CultureInfo.CurrentUICulture)} {currency}";

    private static string Date(DateTimeOffset? date) =>
        date?.UtcDateTime.ToString("d MMM yyyy HH:mm 'UTC'", CultureInfo.CurrentUICulture) ?? "—";
}
