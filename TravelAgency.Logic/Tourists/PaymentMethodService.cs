using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using TravelAgency.Core;
using TravelAgency.DataBase;
using TravelAgency.Logic.Core;

namespace TravelAgency.Logic.Tourists;

public class PaymentMethodResponse
{
    public Guid Id { get; set; }
    public string Type { get; set; } = "";
    public string Label { get; set; } = "";
    public bool IsDefault { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}

// The payment methods a tourist saved in Stripe: only the tourist sees, uses and deletes them
public interface IPaymentMethodService
{
    Task<ApiResponse<List<PaymentMethodResponse>>> List(UserBasic user);

    Task<ApiResponse> Delete(Guid id, UserBasic user);

    Task<ApiResponse> SetDefault(Guid id, UserBasic user);
}

public class PaymentMethodService : IPaymentMethodService
{
    private readonly TravelAgencyContext _context;
    private readonly IPaymentGateway _gateway;
    private readonly ILogger<PaymentMethodService> _logger;

    public PaymentMethodService(TravelAgencyContext context, IPaymentGateway gateway, ILogger<PaymentMethodService> logger)
    {
        _context = context;
        _gateway = gateway;
        _logger = logger;
    }

    public async Task<ApiResponse<List<PaymentMethodResponse>>> List(UserBasic user) =>
        new(await _context.SavedPaymentMethods.AsNoTracking()
            .Where(m => m.TouristId == user.Id)
            .OrderByDescending(m => m.IsDefault).ThenByDescending(m => m.CreatedAt)
            .Select(m => new PaymentMethodResponse
            {
                Id = m.Id, Type = m.Type, Label = m.Label, IsDefault = m.IsDefault, CreatedAt = m.CreatedAt
            })
            .ToListAsync());

    // detached in Stripe too, so it cannot be charged again; the next one becomes the default
    public async Task<ApiResponse> Delete(Guid id, UserBasic user)
    {
        var method = await _context.SavedPaymentMethods.FirstOrDefaultAsync(m => m.Id == id && m.TouristId == user.Id);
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
            var next = await _context.SavedPaymentMethods
                .Where(m => m.TouristId == user.Id && m.Id != id)
                .OrderByDescending(m => m.CreatedAt).FirstOrDefaultAsync();
            if (next is not null) next.IsDefault = true;
        }

        await _context.SaveChangesAsync();
        _logger.LogInformation("Tourist {TouristId} deleted payment method {MethodId}", user.Id, id);
        return new ApiResponse();
    }

    public async Task<ApiResponse> SetDefault(Guid id, UserBasic user)
    {
        var methods = await _context.SavedPaymentMethods.Where(m => m.TouristId == user.Id).ToListAsync();
        if (methods.All(m => m.Id != id)) return new NotFound(Messages.PaymentMethodNotFound);

        foreach (var method in methods) method.IsDefault = method.Id == id;
        await _context.SaveChangesAsync();
        return new ApiResponse();
    }
}
