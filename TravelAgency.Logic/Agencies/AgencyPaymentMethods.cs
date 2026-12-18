using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using TravelAgency.Core;
using TravelAgency.DataBase;
using TravelAgency.Domain.Users;
using TravelAgency.Logic.Core;
using TravelAgency.Logic.Request;
using TravelAgency.Logic.Tourists;

namespace TravelAgency.Logic.Agencies;

// POST /Agency/me/fee/payment and /Agency/me/settlements/{id}/payment: how the agency pays
public class AgencyPaymentRequest : IOnlinePaymentOptions
{
    public Guid? PaymentMethodId { get; set; }

    public bool SavePaymentMethod { get; set; }
}

// The payment methods an agency saved in Stripe for its registration fee and the settlements it owes:
// only its admin uses them, and only the label is kept
public class AgencyPaymentMethods
{
    private readonly TravelAgencyContext _context;
    private readonly IPaymentGateway _gateway;
    private readonly ILogger<AgencyPaymentMethods> _logger;

    public AgencyPaymentMethods(TravelAgencyContext context, IPaymentGateway gateway, ILogger<AgencyPaymentMethods> logger)
    {
        _context = context;
        _gateway = gateway;
        _logger = logger;
    }

    public Task<Guid?> AgencyOf(UserBasic user) =>
        _context.UserAgencies.Where(u => u.Id == user.Id && u.Role == Roles.AdminAgency)
            .Select(u => (Guid?)u.AgencyId).FirstOrDefaultAsync();

    // the customer and the saved method of a payment of the agency (a customer only when it uses a saved
    // method or saves the new one)
    public async Task<ApiResponse<(string? Customer, string? Method)>> Resolve(Guid agencyId, IOnlinePaymentOptions options)
    {
        string? method = null;
        if (options.PaymentMethodId is { } id)
        {
            method = await _context.SavedPaymentMethods.AsNoTracking()
                .Where(m => m.Id == id && m.AgencyId == agencyId).Select(m => m.ProviderMethodId).FirstOrDefaultAsync();
            if (method is null) return new NotFound<(string?, string?)>(Messages.PaymentMethodNotFound);
        }

        if (method is null && !options.SavePaymentMethod) return new ApiResponse<(string?, string?)>((null, null));

        var agency = await _context.Agencies.FirstAsync(a => a.Id == agencyId);
        agency.StripeCustomerId ??= await _gateway.CreateCustomer(agency.Name, agency.ContactEmail);
        await _context.SaveChangesAsync();
        return new ApiResponse<(string?, string?)>((agency.StripeCustomerId, method));
    }

    // the method of a paid charge, saved (the first one is the default)
    public async Task Save(Guid agencyId, string providerMethodId)
    {
        if (await _context.SavedPaymentMethods.AnyAsync(m => m.AgencyId == agencyId && m.ProviderMethodId == providerMethodId))
            return;

        try
        {
            var method = await _gateway.GetPaymentMethod(providerMethodId);
            _context.SavedPaymentMethods.Add(new SavedPaymentMethod(null, method.Id, method.Type, method.Label)
            {
                AgencyId = agencyId,
                IsDefault = !await _context.SavedPaymentMethods.AnyAsync(m => m.AgencyId == agencyId)
            });
            await _context.SaveChangesAsync();
            _logger.LogInformation("Agency {AgencyId} saved a payment method", agencyId);
        }
        catch (PaymentGatewayException e)
        {
            _logger.LogWarning("Payment method of agency {AgencyId} not saved: {Error}", agencyId, e.Message);
        }
    }

    public async Task<ApiResponse<List<PaymentMethodResponse>>> List(UserBasic user)
    {
        var agencyId = await AgencyOf(user);
        if (agencyId is null) return new Forbidden<List<PaymentMethodResponse>>(Messages.NotAdminOfAgency);

        return new(await _context.SavedPaymentMethods.AsNoTracking().Where(m => m.AgencyId == agencyId)
            .OrderByDescending(m => m.IsDefault).ThenByDescending(m => m.CreatedAt)
            .Select(m => new PaymentMethodResponse
            {
                Id = m.Id, Type = m.Type, Label = m.Label, IsDefault = m.IsDefault, CreatedAt = m.CreatedAt
            }).ToListAsync());
    }

    public async Task<ApiResponse> Delete(Guid id, UserBasic user)
    {
        var agencyId = await AgencyOf(user);
        var method = await _context.SavedPaymentMethods.FirstOrDefaultAsync(m => m.Id == id && m.AgencyId == agencyId && agencyId != null);
        if (method is null) return new NotFound(Messages.PaymentMethodNotFound);

        try
        {
            await _gateway.DetachPaymentMethod(method.ProviderMethodId);
        }
        catch (PaymentGatewayException e)
        {
            return new BadRequest(e.Message);
        }

        _context.SavedPaymentMethods.Remove(method);
        if (method.IsDefault)
        {
            var next = await _context.SavedPaymentMethods.Where(m => m.AgencyId == agencyId && m.Id != id)
                .OrderByDescending(m => m.CreatedAt).FirstOrDefaultAsync();
            if (next is not null) next.IsDefault = true;
        }

        await _context.SaveChangesAsync();
        return new ApiResponse();
    }

    public async Task<ApiResponse> SetDefault(Guid id, UserBasic user)
    {
        var agencyId = await AgencyOf(user);
        var methods = await _context.SavedPaymentMethods.Where(m => m.AgencyId == agencyId && agencyId != null).ToListAsync();
        if (methods.All(m => m.Id != id)) return new NotFound(Messages.PaymentMethodNotFound);

        foreach (var method in methods) method.IsDefault = method.Id == id;
        await _context.SaveChangesAsync();
        return new ApiResponse();
    }
}
