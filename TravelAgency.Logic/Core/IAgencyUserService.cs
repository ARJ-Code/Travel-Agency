using TravelAgency.Core;
using TravelAgency.Logic.Request;

namespace TravelAgency.Logic.Core;

// The admin of an agency activates and deactivates its managers and employees, edits them and sets
// their passwords (creating and deleting them is in IAuthenticationService)
public interface IAgencyUserService
{
    Task<ApiResponse> SetActive(Guid id, bool isActive, UserBasic user);

    Task<ApiResponse> Update(Guid id, UserAgencyRequest request, UserBasic user);

    Task<ApiResponse> SetPassword(Guid id, AdminPasswordRequest request, UserBasic user);
}
