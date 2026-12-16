using System.Globalization;
using System.Resources;

namespace TravelAgency.Core;

// The messages of the API in the language of the request (CultureInfo.CurrentUICulture, set by the
// request localization from Accept-Language): Resources/Messages.resx in English and Messages.es.resx
// in Spanish, with the same keys (LocalizationTests checks it). A new message gets a key in both files
// and a property here.
public static class Messages
{
    private static readonly ResourceManager Resources =
        new("TravelAgency.Core.Resources.Messages", typeof(Messages).Assembly);

    private static string Get(string key) => Resources.GetString(key, CultureInfo.CurrentUICulture) ?? key;

    // the title of a ProblemDetails of the status, or null for the ones without a translation
    public static string? Title(int? status) =>
        status is null ? null : Resources.GetString($"Title{status}", CultureInfo.CurrentUICulture);

    public static string TitleValidation => Get(nameof(TitleValidation));

    // the name of a field of a request in the validation messages, or null to keep the default one
    public static string? Field(string member) => Resources.GetString($"Field{member}", CultureInfo.CurrentUICulture);

    public static string NoPermission => Get(nameof(NoPermission));
    public static string NotAdminOfAgency => Get(nameof(NotAdminOfAgency));
    public static string NotAdminOfApp => Get(nameof(NotAdminOfApp));
    public static string IncorrectCredentials => Get(nameof(IncorrectCredentials));
    public static string IncorrectPassword => Get(nameof(IncorrectPassword));
    public static string InvalidRole => Get(nameof(InvalidRole));
    public static string PasswordTooShort => Get(nameof(PasswordTooShort));
    public static string UserExists => Get(nameof(UserExists));
    public static string AgencyExists => Get(nameof(AgencyExists));
    public static string CannotDeleteYourself => Get(nameof(CannotDeleteYourself));
    public static string CannotDeleteUserNotFromApp => Get(nameof(CannotDeleteUserNotFromApp));
    public static string UserNotFound => Get(nameof(UserNotFound));
    public static string AgencyNotFound => Get(nameof(AgencyNotFound));
    public static string NoFileToUpload => Get(nameof(NoFileToUpload));
    public static string ImageUploadFailed => Get(nameof(ImageUploadFailed));
    public static string OfferExists => Get(nameof(OfferExists));
    public static string PackageNameExists => Get(nameof(PackageNameExists));
    public static string OfferNotValid => Get(nameof(OfferNotValid));
    public static string OfferNotFound => Get(nameof(OfferNotFound));
    public static string OfferInUse => Get(nameof(OfferInUse));
    public static string OfferNotSingle => Get(nameof(OfferNotSingle));
    public static string OfferNotHotel => Get(nameof(OfferNotHotel));
    public static string OfferNotExcursion => Get(nameof(OfferNotExcursion));
    public static string OfferNotFlight => Get(nameof(OfferNotFlight));
    public static string OfferExpired => Get(nameof(OfferExpired));
    public static string HotelOfferNotFound => Get(nameof(HotelOfferNotFound));
    public static string ExcursionOfferNotFound => Get(nameof(ExcursionOfferNotFound));
    public static string FlightOfferNotFound => Get(nameof(FlightOfferNotFound));
    public static string PackageNotFound => Get(nameof(PackageNotFound));
    public static string PackageInUse => Get(nameof(PackageInUse));
    public static string PackageOfSingleOffer => Get(nameof(PackageOfSingleOffer));
    public static string PackageNeedsOffer => Get(nameof(PackageNeedsOffer));
    public static string DiscountRange => Get(nameof(DiscountRange));
    public static string PackageExpired => Get(nameof(PackageExpired));
    public static string ReserveNeedsPerson => Get(nameof(ReserveNeedsPerson));
    public static string RepeatedIdentities => Get(nameof(RepeatedIdentities));
    public static string NoAvailability => Get(nameof(NoAvailability));
    public static string TravelDateNotAllowed => Get(nameof(TravelDateNotAllowed));
    public static string TravelDateRequired => Get(nameof(TravelDateRequired));
    public static string TravelDateAfterSale => Get(nameof(TravelDateAfterSale));
    public static string ReactionExists => Get(nameof(ReactionExists));
    public static string ReactionNotFound => Get(nameof(ReactionNotFound));
    public static string CityExists => Get(nameof(CityExists));
    public static string CityNotFound => Get(nameof(CityNotFound));
    public static string CityInUse => Get(nameof(CityInUse));
    public static string ExcursionExists => Get(nameof(ExcursionExists));
    public static string ExcursionNotFound => Get(nameof(ExcursionNotFound));
    public static string ExcursionNeedsActivityAndPlace => Get(nameof(ExcursionNeedsActivityAndPlace));
    public static string ExcursionHasOffer => Get(nameof(ExcursionHasOffer));
    public static string FacilityExists => Get(nameof(FacilityExists));
    public static string FacilityNotFound => Get(nameof(FacilityNotFound));
    public static string FacilityInUse => Get(nameof(FacilityInUse));
    public static string FlightExists => Get(nameof(FlightExists));
    public static string FlightNotFound => Get(nameof(FlightNotFound));
    public static string FlightHasOffer => Get(nameof(FlightHasOffer));
    public static string SameOriginAndDestination => Get(nameof(SameOriginAndDestination));
    public static string OriginNotFound => Get(nameof(OriginNotFound));
    public static string DestinationNotFound => Get(nameof(DestinationNotFound));
    public static string NegativeDuration => Get(nameof(NegativeDuration));
    public static string HotelExists => Get(nameof(HotelExists));
    public static string HotelNotFound => Get(nameof(HotelNotFound));
    public static string HotelHasOffer => Get(nameof(HotelHasOffer));
    public static string HotelHasExcursion => Get(nameof(HotelHasExcursion));
    public static string TouristActivityExists => Get(nameof(TouristActivityExists));
    public static string TouristActivityNotFound => Get(nameof(TouristActivityNotFound));
    public static string TouristActivityHasExcursion => Get(nameof(TouristActivityHasExcursion));
    public static string TouristPlaceExists => Get(nameof(TouristPlaceExists));
    public static string TouristPlaceNotFound => Get(nameof(TouristPlaceNotFound));
    public static string TouristPlaceHasHotel => Get(nameof(TouristPlaceHasHotel));
    public static string TouristPlaceHasExcursion => Get(nameof(TouristPlaceHasExcursion));
    public static string PackageNotAvailable => Get(nameof(PackageNotAvailable));
    public static string OfferNotAvailable => Get(nameof(OfferNotAvailable));
    public static string AccountDisabled => Get(nameof(AccountDisabled));
    public static string AgencyDisabled => Get(nameof(AgencyDisabled));
    public static string CannotChangeYourOwnState => Get(nameof(CannotChangeYourOwnState));
    public static string IdentityOfAnotherPerson => Get(nameof(IdentityOfAnotherPerson));
    public static string TravelerNotFound => Get(nameof(TravelerNotFound));
    public static string TravelerExists => Get(nameof(TravelerExists));
    public static string SessionEnded => Get(nameof(SessionEnded));
    public static string RoleCannotChange => Get(nameof(RoleCannotChange));
    public static string OnlyTouristsHaveIdentity => Get(nameof(OnlyTouristsHaveIdentity));
    public static string IdentityInUse => Get(nameof(IdentityInUse));
    public static string AgencyPendingApproval => Get(nameof(AgencyPendingApproval));
    public static string AgencyRejected(string reason) => string.Format(Get(nameof(AgencyRejected)), reason);
    public static string AgencyNotPending => Get(nameof(AgencyNotPending));
    public static string AgencyAlreadyApproved => Get(nameof(AgencyAlreadyApproved));
    public static string DocumentNotFound => Get(nameof(DocumentNotFound));
    public static string DocumentNotValid => Get(nameof(DocumentNotValid));
    public static string DocumentUploadFailed => Get(nameof(DocumentUploadFailed));
    public static string ImageNotFound => Get(nameof(ImageNotFound));
    public static string ValidationPhone => Get(nameof(ValidationPhone));
    public static string ValidationWebsite => Get(nameof(ValidationWebsite));
    public static string ValidationCurrency => Get(nameof(ValidationCurrency));
    public static string ValidationCountry => Get(nameof(ValidationCountry));
    public static string ValidationDocumentType(string types) => string.Format(Get(nameof(ValidationDocumentType)), types);
    public static string ElementNotFound => Get(nameof(ElementNotFound));
    public static string InvalidQuery(string error) => string.Format(Get(nameof(InvalidQuery)), error);
    public static string CannotBeExpanded(string name) => string.Format(Get(nameof(CannotBeExpanded)), name);
    public static string UserFieldsNeedSelect => Get(nameof(UserFieldsNeedSelect));
    public static string PasswordCannotBeSelected => Get(nameof(PasswordCannotBeSelected));
    public static string ValidationEndBeforeStart => Get(nameof(ValidationEndBeforeStart));
    public static string ValidationSaleUntilWithDates => Get(nameof(ValidationSaleUntilWithDates));
    public static string ValidationAgencyRole(string role, string other) => string.Format(Get(nameof(ValidationAgencyRole)), role, other);
    public static string ValidationReserveNeedsPerson => Get(nameof(ValidationReserveNeedsPerson));
    public static string PaymentsNotConfigured => Get(nameof(PaymentsNotConfigured));
    public static string PaymentProviderUnavailable => Get(nameof(PaymentProviderUnavailable));
    public static string InvalidWebhookSignature => Get(nameof(InvalidWebhookSignature));
    public static string ReserveNotFound => Get(nameof(ReserveNotFound));
    public static string ReserveNotPending => Get(nameof(ReserveNotPending));
    public static string ReserveExpired => Get(nameof(ReserveExpired));
    public static string PaymentNotCompleted => Get(nameof(PaymentNotCompleted));
    public static string PaymentFailed(string a0) => string.Format(Get(nameof(PaymentFailed)), a0);
    public static string PaymentMethodNotFound => Get(nameof(PaymentMethodNotFound));
    public static string AgencyFeePending => Get(nameof(AgencyFeePending));
    public static string AgencyFeeNotPending => Get(nameof(AgencyFeeNotPending));
    public static string AgencyFeePaymentNotFound => Get(nameof(AgencyFeePaymentNotFound));
    public static string ReserveAlreadyCancelled => Get(nameof(ReserveAlreadyCancelled));
    public static string ReserveAlreadyStarted => Get(nameof(ReserveAlreadyStarted));
    public static string RefundTooLarge(string a0) => string.Format(Get(nameof(RefundTooLarge)), a0);
    public static string ValidationCancellationPolicy => Get(nameof(ValidationCancellationPolicy));
    public static string SettlementOverdue => Get(nameof(SettlementOverdue));
    public static string SettlementNotFound => Get(nameof(SettlementNotFound));
    public static string SettlementNotPayout => Get(nameof(SettlementNotPayout));
    public static string SettlementNotCharge => Get(nameof(SettlementNotCharge));
    public static string MissingPayoutAccount => Get(nameof(MissingPayoutAccount));
    public static string ValidationCommissionRates => Get(nameof(ValidationCommissionRates));
    public static string PdfReceipt => Get(nameof(PdfReceipt));
    public static string PdfTicket => Get(nameof(PdfTicket));
    public static string PdfReserve => Get(nameof(PdfReserve));
    public static string PdfPayment => Get(nameof(PdfPayment));
    public static string PdfAgency => Get(nameof(PdfAgency));
    public static string PdfTravelers => Get(nameof(PdfTravelers));
    public static string PdfOffers => Get(nameof(PdfOffers));
    public static string PdfNumber => Get(nameof(PdfNumber));
    public static string PdfDate => Get(nameof(PdfDate));
    public static string PdfStatus => Get(nameof(PdfStatus));
    public static string PdfPackage => Get(nameof(PdfPackage));
    public static string PdfStarts => Get(nameof(PdfStarts));
    public static string PdfAmount => Get(nameof(PdfAmount));
    public static string PdfRefunded => Get(nameof(PdfRefunded));
    public static string PdfMethod => Get(nameof(PdfMethod));
    public static string PdfPaidAt => Get(nameof(PdfPaidAt));
    public static string PdfFeeReceipt => Get(nameof(PdfFeeReceipt));
    public static string PdfSettlementReceipt => Get(nameof(PdfSettlementReceipt));
    public static string PdfSettlement => Get(nameof(PdfSettlement));
    public static string PdfUntil => Get(nameof(PdfUntil));
    public static string PdfReference => Get(nameof(PdfReference));
    public static string PdfAccount => Get(nameof(PdfAccount));
    public static string PdfShowTicket => Get(nameof(PdfShowTicket));
    public static string PdfOnline => Get(nameof(PdfOnline));
    public static string PdfCounter => Get(nameof(PdfCounter));
    public static string ReserveNotConfirmed => Get(nameof(ReserveNotConfirmed));
    public static string TicketInvalid => Get(nameof(TicketInvalid));
    public static string TicketAlreadyUsed => Get(nameof(TicketAlreadyUsed));
    public static string TicketTripEnded => Get(nameof(TicketTripEnded));
    public static string TicketCancelled => Get(nameof(TicketCancelled));
    public static string FeeNotPaid => Get(nameof(FeeNotPaid));
    public static string NotAvailableItem(string a0) => string.Format(Get(nameof(NotAvailableItem)), a0);
    public static string NoAvailabilityFor(string a0) => string.Format(Get(nameof(NoAvailabilityFor)), a0);
    public static string CheckoutMixedCurrencies => Get(nameof(CheckoutMixedCurrencies));
    public static string ValidationCheckoutPeople => Get(nameof(ValidationCheckoutPeople));
    public static string ValidationCheckoutPerson => Get(nameof(ValidationCheckoutPerson));
}
