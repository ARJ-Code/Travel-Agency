using TravelAgency.Core;
using TravelAgency.DataBase.Queries.Admin;
using TravelAgency.Logic.Request;

namespace TravelAgency.Logic.Core;

// The users of the app activate and deactivate the users and agencies of the platform, and edit the
// users
public interface IAccountAdminService
{
    Task<ApiResponse> SetUserActive(Guid id, bool isActive, UserBasic user);

    Task<ApiResponse> SetAgencyActive(Guid id, bool isActive, UserBasic user);

    Task<ApiResponse<AdminUser>> UpdateUser(Guid id, AdminUserRequest request, UserBasic user);

    Task<ApiResponse> SetUserPassword(Guid id, AdminPasswordRequest request, UserBasic user);
}
