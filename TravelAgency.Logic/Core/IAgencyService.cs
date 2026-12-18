using TravelAgency.Core;
using TravelAgency.DataBase.Queries.Admin;
using TravelAgency.Logic.Request;
using TravelAgency.Logic.Response;

namespace TravelAgency.Logic.Core;

// The agencies: their registration and review, their profile (the agency's own and the public one) and
// their editing by the app
public interface IAgencyService
{
    Task<ApiResponse<AgencyRegistrationResponse>> Register(RegisterAgencyRequest request);

    Task<ApiResponse<AgencyRegistrationResponse>> Resubmit(UserBasic user);

    Task<ApiResponse> AttachDocuments(AgencyDocumentsRequest request, UserBasic user);

    Task<ApiResponse<AgencyDocumentResponse>> UploadDocument(AgencyDocumentRequest request);

    Task<ApiResponse<AgencyProfileResponse>> GetOwn(UserBasic user);

    Task<ApiResponse<AgencyProfileResponse>> UpdateOwn(AgencyContactRequest request, UserBasic user);

    Task<ApiResponse<PublicAgencyResponse>> GetPublic(Guid id);

    // the cancellation policy of the agency of the user (#15): no steps for the one of the platform
    Task<ApiResponse<AgencyProfileResponse>> SetCancellationPolicy(CancellationPolicyRequest request, UserBasic user);

    Task<ApiResponse> Approve(Guid id, UserBasic user);

    Task<ApiResponse> Reject(Guid id, AgencyRejectRequest request, UserBasic user);

    Task<ApiResponse<AdminAgency>> Update(Guid id, AdminAgencyRequest request, UserBasic user);
}

// The settings of the platform: the registration fee of agencies
public interface ISettingsService
{
    Task<ApiResponse<AgencyFeeResponse>> GetAgencyFee();

    Task<ApiResponse<AgencyFeeResponse>> SetAgencyFee(AgencyFeeRequest request, UserBasic user);
}
