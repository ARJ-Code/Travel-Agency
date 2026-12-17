using FluentValidation;
using TravelAgency.Core;
using TravelAgency.DataBase.Catalogs;
using TravelAgency.Domain.Offers;
using TravelAgency.Domain.Payments;
using TravelAgency.Logic.Request;

namespace TravelAgency.Logic.Validation;

// The shape of the requests, checked before the services (a 400 with every error). The rules that
// need the database (unique names, permissions, availability) stay in the services.

public static class Rules
{
    public const int MinPasswordLength = 6;

    public static IRuleBuilderOptions<T, string> Password<T>(this IRuleBuilder<T, string> rule) =>
        rule.NotEmpty().MinimumLength(MinPasswordLength);

    public static IRuleBuilderOptions<T, string> Email<T>(this IRuleBuilder<T, string> rule) =>
        rule.NotEmpty().EmailAddress().MaximumLength(254);

    public static IRuleBuilderOptions<T, string> Text<T>(this IRuleBuilder<T, string> rule, int maxLength = 200) =>
        rule.NotEmpty().MaximumLength(maxLength);

    // the ISO 3166-1 alpha-2 code of a country of the catalog (CU)
    public static IRuleBuilderOptions<T, string> Country<T>(this IRuleBuilder<T, string> rule) =>
        rule.NotEmpty().Must(CountryCatalog.Exists).WithMessage(_ => Messages.ValidationCountry);
}

public class LoginRequestValidator : AbstractValidator<LoginRequest>
{
    public LoginRequestValidator()
    {
        RuleFor(x => x.Email).NotEmpty();
        RuleFor(x => x.Password).NotEmpty();
    }
}

public class UserIdentityRequestValidator : AbstractValidator<UserIdentityRequest>
{
    public UserIdentityRequestValidator()
    {
        RuleFor(x => x.Name).Text();
        RuleFor(x => x.IdentityDocument).Text(50);
        RuleFor(x => x.NationalityCode).Country();
    }
}

public class RegisterTouristRequestValidator : AbstractValidator<RegisterTouristRequest>
{
    public RegisterTouristRequestValidator()
    {
        RuleFor(x => x.Email).Email();
        RuleFor(x => x.Password).Password();
        RuleFor(x => x.Name).Text();
        RuleFor(x => x.UserIdentity).NotNull().SetValidator(new UserIdentityRequestValidator());
    }
}

public class CityRequestValidator : AbstractValidator<CityRequest>
{
    public CityRequestValidator()
    {
        RuleFor(x => x.Name).Text();
        RuleFor(x => x.CountryCode).Country();
        RuleFor(x => x.ImageId).NotEqual(Guid.Empty);
    }
}

public class AgencyContactRequestValidator : AbstractValidator<AgencyContactRequest>
{
    public AgencyContactRequestValidator()
    {
        RuleFor(x => x.Address).Text(300);
        RuleFor(x => x.Phone).NotEmpty().Matches(@"^\+?[0-9 ()-]{6,30}$").WithMessage(_ => Messages.ValidationPhone);
        RuleFor(x => x.ContactEmail).Email();
        RuleFor(x => x.Website).MaximumLength(300)
            .Must(url => Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https")
            .When(x => !string.IsNullOrEmpty(x.Website)).WithMessage(_ => Messages.ValidationWebsite);
        RuleFor(x => x.Description).MaximumLength(2000);
        RuleFor(x => x.FaxNumber).GreaterThan(0).When(x => x.FaxNumber is not null);
        RuleFor(x => x.LogoId).NotEqual(Guid.Empty).When(x => x.LogoId is not null);
    }
}

public class AdminAgencyRequestValidator : AbstractValidator<AdminAgencyRequest>
{
    public AdminAgencyRequestValidator()
    {
        Include(new AgencyContactRequestValidator());
        RuleFor(x => x.Name).Text();
        RuleFor(x => x.LegalName).Text();
        RuleFor(x => x.TaxId).Text(50);
        RuleFor(x => x.CountryCode).Country();
    }
}

public class RegisterAgencyRequestValidator : AbstractValidator<RegisterAgencyRequest>
{
    public RegisterAgencyRequestValidator()
    {
        Include(new AgencyContactRequestValidator());
        RuleFor(x => x.Email).Email();
        RuleFor(x => x.Password).Password();
        RuleFor(x => x.Name).Text();
        RuleFor(x => x.NameAgency).Text();
        RuleFor(x => x.LegalName).Text();
        RuleFor(x => x.TaxId).Text(50);
        RuleFor(x => x.CountryCode).Country();
        RuleFor(x => x.DocumentIds).Must(ids => ids!.Count <= 20).When(x => x.DocumentIds is not null);
    }
}

public class AgencyDocumentsRequestValidator : AbstractValidator<AgencyDocumentsRequest>
{
    public AgencyDocumentsRequestValidator()
    {
        RuleFor(x => x.DocumentIds).NotEmpty().Must(ids => ids.Count <= 20);
    }
}

public class AgencyRejectRequestValidator : AbstractValidator<AgencyRejectRequest>
{
    public AgencyRejectRequestValidator()
    {
        RuleFor(x => x.Reason).Text(1000);
    }
}

public class AgencyFeeRequestValidator : AbstractValidator<AgencyFeeRequest>
{
    public AgencyFeeRequestValidator()
    {
        RuleFor(x => x.Amount).GreaterThanOrEqualTo(0).PrecisionScale(18, 2, true);
        RuleFor(x => x.Currency).NotEmpty().Matches("^[A-Z]{3}$").WithMessage(_ => Messages.ValidationCurrency);
    }
}

public class AgencyDocumentRequestValidator : AbstractValidator<AgencyDocumentRequest>
{
    public AgencyDocumentRequestValidator()
    {
        RuleFor(x => x.File).NotNull();
        RuleFor(x => x.Type).Must(type => AgencyDocumentTypes.All.Contains(type))
            .WithMessage(_ => Messages.ValidationDocumentType(string.Join(", ", AgencyDocumentTypes.All)));
    }
}

public class RegisterUserAgencyRequestValidator : AbstractValidator<RegisterUserAgencyRequest>
{
    public RegisterUserAgencyRequestValidator()
    {
        RuleFor(x => x.Email).Email();
        RuleFor(x => x.Password).Password();
        RuleFor(x => x.Name).Text();
        RuleFor(x => x.Role).Must(role => role is Roles.EmployeeAgency or Roles.ManagerAgency)
            .WithMessage(_ => Messages.ValidationAgencyRole(Roles.EmployeeAgency, Roles.ManagerAgency));
    }
}

public class UserAgencyRequestValidator : AbstractValidator<UserAgencyRequest>
{
    public UserAgencyRequestValidator()
    {
        RuleFor(x => x.Name).Text();
        RuleFor(x => x.Email).Email();
        RuleFor(x => x.Role).Must(role => role is Roles.EmployeeAgency or Roles.ManagerAgency)
            .WithMessage(_ => Messages.ValidationAgencyRole(Roles.EmployeeAgency, Roles.ManagerAgency));
    }
}

public class RegisterUserAppRequestValidator : AbstractValidator<RegisterUserAppRequest>
{
    public RegisterUserAppRequestValidator()
    {
        RuleFor(x => x.Email).Email();
        RuleFor(x => x.Password).Password();
        RuleFor(x => x.Name).Text();
    }
}

public class AdminUserRequestValidator : AbstractValidator<AdminUserRequest>
{
    public AdminUserRequestValidator()
    {
        RuleFor(x => x.Name).Text();
        RuleFor(x => x.Email).Email();
        RuleFor(x => x.Role).Must(role => role is Roles.EmployeeAgency or Roles.ManagerAgency)
            .When(x => x.Role is not null)
            .WithMessage(_ => Messages.ValidationAgencyRole(Roles.EmployeeAgency, Roles.ManagerAgency));
        RuleFor(x => x.UserIdentity).SetValidator(new UserIdentityRequestValidator()!).When(x => x.UserIdentity is not null);
    }
}

public class AdminPasswordRequestValidator : AbstractValidator<AdminPasswordRequest>
{
    public AdminPasswordRequestValidator()
    {
        RuleFor(x => x.Password).Password();
    }
}

public class TouristProfileRequestValidator : AbstractValidator<TouristProfileRequest>
{
    public TouristProfileRequestValidator()
    {
        RuleFor(x => x.Name).Text();
        RuleFor(x => x.Email).Email();
        RuleFor(x => x.UserIdentity).NotNull().SetValidator(new UserIdentityRequestValidator());
    }
}

public class ChangePasswordRequestValidator : AbstractValidator<ChangePasswordRequest>
{
    public ChangePasswordRequestValidator()
    {
        RuleFor(x => x.OldPassword).NotEmpty();
        RuleFor(x => x.NewPassword).Password();
    }
}

public abstract class OfferRequestValidator<TRequest, TOffer> : AbstractValidator<TRequest>
    where TRequest : OfferRequest<TOffer> where TOffer : Offer
{
    protected OfferRequestValidator()
    {
        RuleFor(x => x.Name).Text();
        RuleFor(x => x.Description).Text(2000);
        RuleFor(x => x.Availability).GreaterThanOrEqualTo(0);
        RuleFor(x => x.Price).GreaterThanOrEqualTo(0).PrecisionScale(18, 2, true);
        // fixed dates (both) or none, and then optionally the end of the sale
        RuleFor(x => x.StartDate).NotNull().When(x => x.EndDate is not null);
        RuleFor(x => x.EndDate).NotNull().When(x => x.StartDate is not null);
        RuleFor(x => x.EndDate).GreaterThanOrEqualTo(x => x.StartDate)
            .When(x => x.StartDate is not null && x.EndDate is not null)
            .WithMessage(_ => Messages.ValidationEndBeforeStart);
        RuleFor(x => x.SaleUntil).Null().When(x => x.StartDate is not null)
            .WithMessage(_ => Messages.ValidationSaleUntilWithDates);
        RuleFor(x => x.SaleUntil).GreaterThan(_ => DateTimeOffset.UtcNow).When(x => x.SaleUntil is not null);
        RuleFor(x => x.ImageId).NotEmpty();
        RuleFor(x => x.Facilities).NotNull();
    }
}

public class HotelOfferRequestValidator : OfferRequestValidator<HotelOfferRequest, HotelOffer>
{
    public HotelOfferRequestValidator()
    {
        RuleFor(x => x.HotelId).NotEmpty();
    }
}

public class ExcursionOfferRequestValidator : OfferRequestValidator<ExcursionOfferRequest, ExcursionOffer>
{
    public ExcursionOfferRequestValidator()
    {
        RuleFor(x => x.ExcursionId).NotEmpty();
    }
}

public class FlightOfferRequestValidator : OfferRequestValidator<FlightOfferRequest, FlightOffer>
{
    public FlightOfferRequestValidator()
    {
        RuleFor(x => x.FlightId).NotEmpty();
    }
}

public class PackageRequestValidator : AbstractValidator<PackageRequest>
{
    public PackageRequestValidator()
    {
        RuleFor(x => x.Name).Text();
        RuleFor(x => x.Description).Text(2000);
        RuleFor(x => x.Discount).InclusiveBetween(0, 100).PrecisionScale(5, 2, true);
        RuleFor(x => x.HotelOffers).NotNull();
        RuleFor(x => x.ExcursionOffers).NotNull();
        RuleFor(x => x.FlightOffers).NotNull();
    }
}

public abstract class ReserveRequestValidator<TRequest, TReserve, TPayment> : AbstractValidator<TRequest>
    where TRequest : ReserveRequest<TReserve, TPayment> where TReserve : Reserve where TPayment : Payment
{
    protected ReserveRequestValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.UserIdentity).SetValidator(new UserIdentityRequestValidator()!).When(x => x.UserIdentity is not null);
        RuleForEach(x => x.UserIdentities).SetValidator(new UserIdentityRequestValidator());
        RuleFor(x => x.TravelDate).GreaterThan(_ => DateTimeOffset.UtcNow).When(x => x.TravelDate is not null);
    }
}

public class ReserveTouristRequestValidator
    : ReserveRequestValidator<ReserveTouristRequest, ReserveTourist, PaymentOnline>
{
    public ReserveTouristRequestValidator()
    {
        RuleFor(x => x.UserIdentities).NotEmpty().When(x => x.TravelerIds is not { Count: > 0 })
            .WithMessage(_ => Messages.ValidationReserveNeedsPerson);
    }
}

public class ReserveTicketRequestValidator
    : ReserveRequestValidator<ReserveTicketRequest, ReserveTicket, PaymentTicket>
{
    public ReserveTicketRequestValidator()
    {
        RuleFor(x => x.UserIdentity).NotNull();
        RuleFor(x => x.UserIdentities).NotEmpty().WithMessage(_ => Messages.ValidationReserveNeedsPerson);
    }
}

public class ReactionRequestValidator : AbstractValidator<ReactionRequest>
{
    public ReactionRequestValidator()
    {
        RuleFor(x => x.OfferId).NotEmpty();
        RuleFor(x => x.ReactionState).IsInEnum();
    }
}

public class ActivationRequestValidator : AbstractValidator<ActivationRequest>
{
    public ActivationRequestValidator()
    {
        RuleFor(x => x.IsActive).NotNull();
    }
}

public class CancelReserveRequestValidator : AbstractValidator<CancelReserveRequest>
{
    public CancelReserveRequestValidator()
    {
        RuleFor(x => x.Amount).GreaterThanOrEqualTo(0).PrecisionScale(18, 2, true).When(x => x.Amount is not null);
    }
}

public class CancellationPolicyRequestValidator : AbstractValidator<CancellationPolicyRequest>
{
    public CancellationPolicyRequestValidator()
    {
        RuleFor(x => x.Tiers).NotNull().Must(tiers => tiers.Count <= 10 &&
                tiers.All(t => t.DaysBefore is >= 0 and <= 365 && t.RefundPercent is >= 0 and <= 100) &&
                tiers.Select(t => t.DaysBefore).Distinct().Count() == tiers.Count)
            .WithMessage(_ => Messages.ValidationCancellationPolicy);
    }
}

public class SettlementPaidRequestValidator : AbstractValidator<TravelAgency.Logic.Settlements.SettlementPaidRequest>
{
    public SettlementPaidRequestValidator()
    {
        RuleFor(x => x.Reference).NotEmpty().MaximumLength(200);
    }
}

public class PayoutAccountRequestValidator : AbstractValidator<TravelAgency.Logic.Settlements.PayoutAccountRequest>
{
    public PayoutAccountRequestValidator()
    {
        RuleFor(x => x.Holder).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Bank).NotEmpty().MaximumLength(200);
        RuleFor(x => x.AccountNumber).NotEmpty().Matches("^[A-Za-z0-9 ]{6,64}$");
        RuleFor(x => x.Currency).NotEmpty().Matches("^[A-Z]{3}$").WithMessage(_ => Messages.ValidationCurrency);
        RuleFor(x => x.Password).NotEmpty();
    }
}

public class CommissionRatesRequestValidator : AbstractValidator<TravelAgency.Logic.Settlements.CommissionRatesRequest>
{
    public CommissionRatesRequestValidator()
    {
        RuleFor(x => x.Online).InclusiveBetween(0, 100).PrecisionScale(5, 2, true);
        RuleFor(x => x.Counter).InclusiveBetween(0, 100).PrecisionScale(5, 2, true)
            .LessThan(x => x.Online).WithMessage(_ => Messages.ValidationCommissionRates);
    }
}

public class TicketCheckRequestValidator : AbstractValidator<TravelAgency.Logic.Documents.TicketCheckRequest>
{
    public TicketCheckRequestValidator()
    {
        RuleFor(x => x.Token).NotEmpty().MaximumLength(200);
    }
}

public class CheckoutRequestValidator : AbstractValidator<CheckoutRequest>
{
    public CheckoutRequestValidator()
    {
        RuleFor(x => x.Items).NotEmpty().Must(items => items.Count <= 20);
        RuleFor(x => x.People).NotEmpty().Must(people => people.Count <= 50);
        RuleForEach(x => x.People).Must(p => (p.TravelerId is null) != (p.Identity is null))
            .WithMessage(_ => Messages.ValidationCheckoutPerson);
        RuleForEach(x => x.People).ChildRules(person =>
            person.RuleFor(p => p.Identity!).SetValidator(new UserIdentityRequestValidator()).When(p => p.Identity is not null));
        RuleForEach(x => x.Items).ChildRules(item =>
        {
            item.RuleFor(i => i.Id).NotEmpty();
            item.RuleFor(i => i.TravelDate).GreaterThan(_ => DateTimeOffset.UtcNow).When(i => i.TravelDate is not null);
        });
        RuleForEach(x => x.Items)
            .Must((request, item) => item.People.Count > 0 && item.People.Distinct().Count() == item.People.Count &&
                                     item.People.All(p => p >= 0 && p < request.People.Count))
            .WithMessage(_ => Messages.ValidationCheckoutPeople);
        RuleFor(x => x.UserIdentity).SetValidator(new UserIdentityRequestValidator()!).When(x => x.UserIdentity is not null);
    }
}

public class AgencyPaymentRequestValidator : AbstractValidator<TravelAgency.Logic.Agencies.AgencyPaymentRequest>
{
    public AgencyPaymentRequestValidator()
    {
        RuleFor(x => x.PaymentMethodId).NotEqual(Guid.Empty).When(x => x.PaymentMethodId is not null);
    }
}

public class RepublishOfferRequestValidator : AbstractValidator<RepublishOfferRequest>
{
    public RepublishOfferRequestValidator()
    {
        RuleFor(x => x.StartDate).GreaterThan(_ => DateTimeOffset.UtcNow);
        RuleFor(x => x.EndDate).GreaterThanOrEqualTo(x => x.StartDate)
            .WithMessage(_ => Messages.ValidationEndBeforeStart);
        RuleFor(x => x.Availability).GreaterThanOrEqualTo(0);
        RuleFor(x => x.Price).GreaterThanOrEqualTo(0);
        RuleFor(x => x.Price!.Value).PrecisionScale(18, 2, true).When(x => x.Price.HasValue)
            .OverridePropertyName(nameof(RepublishOfferRequest.Price));
    }
}

public class RepublishPackageRequestValidator : AbstractValidator<RepublishPackageRequest>
{
    public RepublishPackageRequestValidator()
    {
        RuleFor(x => x.StartDate).GreaterThan(_ => DateTimeOffset.UtcNow);
        RuleFor(x => x.Availabilities).Must(values => values is null || values.Values.All(v => v >= 0))
            .WithMessage(_ => Messages.OfferNotValid);
    }
}

public class SearchRequestValidator : AbstractValidator<SearchRequest>
{
    // the page sizes of the OData lists (TravelAgencyController.MaxPageSize)
    private const int MaxPageSize = 100;

    public SearchRequestValidator()
    {
        RuleFor(x => x.People).GreaterThanOrEqualTo(1);
        RuleFor(x => x.Skip).GreaterThanOrEqualTo(0);
        RuleFor(x => x.Top).InclusiveBetween(0, MaxPageSize);
        RuleFor(x => x.MinPrice).GreaterThanOrEqualTo(0);
        RuleFor(x => x.MaxPrice).GreaterThanOrEqualTo(0)
            .GreaterThanOrEqualTo(x => x.MinPrice).When(x => x.MinPrice is not null);
        RuleFor(x => x.To).GreaterThanOrEqualTo(x => x.From).When(x => x.From is not null && x.To is not null)
            .WithMessage(_ => Messages.ValidationEndBeforeStart);
        RuleFor(x => x.Type).Must(type => type is null || SearchRequest.Types.Contains(type))
            .WithMessage(_ => Messages.ValidationDocumentType(string.Join(", ", SearchRequest.Types)));
        RuleFor(x => x.Sort).Must(sort => SearchRequest.Sorts.Contains(sort))
            .WithMessage(_ => Messages.ValidationDocumentType(string.Join(", ", SearchRequest.Sorts)));
        RuleFor(x => x.City).MaximumLength(100);
        RuleFor(x => x.Country).MaximumLength(2);
        RuleFor(x => x.Q).MaximumLength(100);
    }
}

public class DashboardRequestValidator : AbstractValidator<DashboardRequest>
{
    public DashboardRequestValidator()
    {
        RuleFor(x => x.Interval).Must(i => DashboardIntervals.All.Contains(i))
            .WithMessage(_ => Messages.ValidationOneOf(string.Join(", ", DashboardIntervals.All)));
        RuleFor(x => x.OrderBy).Must(o => DashboardRequest.Orders.Contains(o))
            .WithMessage(_ => Messages.ValidationOneOf(string.Join(", ", DashboardRequest.Orders)));
        RuleFor(x => x.Top).InclusiveBetween(1, DashboardRequest.MaxTop);
        RuleFor(x => x.To).GreaterThan(x => x.From).When(x => x.From is not null && x.To is not null)
            .WithMessage(_ => Messages.ValidationEndBeforeStart);
        RuleFor(x => x).Must(x =>
            {
                var (from, to) = x.Period(DateTimeOffset.UtcNow);
                return from >= to || (to - from).TotalDays <= x.MaxDays;
            })
            .WithName(nameof(DashboardRequest.From))
            .WithMessage(x => Messages.ValidationPeriodTooLong(x.MaxDays));
    }
}

public class ExportRequestValidator : AbstractValidator<ExportRequest>
{
    public ExportRequestValidator()
    {
        RuleFor(x => x.Format).Must(f => ExportFormats.All.Contains(f))
            .WithMessage(_ => Messages.ValidationOneOf(string.Join(", ", ExportFormats.All)));
        RuleFor(x => x.Delimiter).Must(d => ExportRequest.Delimiters.Contains(d))
            .WithMessage(_ => Messages.ValidationOneOf(string.Join(" ", ExportRequest.Delimiters)));
    }
}
