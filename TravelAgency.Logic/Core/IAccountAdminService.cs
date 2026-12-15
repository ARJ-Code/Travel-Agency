using TravelAgency.Core;

namespace TravelAgency.Logic.Core;

// The users of the app activate and deactivate the users and agencies of the platform
public interface IAccountAdminService
{
    Task<ApiResponse> SetUserActive(Guid id, bool isActive, UserBasic user);

    Task<ApiResponse> SetAgencyActive(Guid id, bool isActive, UserBasic user);
}
