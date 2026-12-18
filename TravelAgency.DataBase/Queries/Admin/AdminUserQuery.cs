using Microsoft.EntityFrameworkCore;
using TravelAgency.Core;
using TravelAgency.DataBase.Core;
using TravelAgency.Domain.Users;

namespace TravelAgency.DataBase.Queries.Admin;

// Every user of the platform, for the users of the app
public class AdminUserQuery : IQueryEntity<AdminUser>
{
    private readonly TravelAgencyContext _context;

    public AdminUserQuery(TravelAgencyContext context)
    {
        _context = context;
    }

    public Task<ApiResponse<IQueryable<AdminUser>>> Get(UserBasic? userBasic)
    {
        if (userBasic?.Role is not (Roles.AdminApp or Roles.EmployeeApp))
            return Task.FromResult<ApiResponse<IQueryable<AdminUser>>>(
                new Forbidden<IQueryable<AdminUser>>(Messages.NotAdminOfApp));

        return Task.FromResult(new ApiResponse<IQueryable<AdminUser>>(_context.Users.AsNoTracking()
            .Select(u => new AdminUser
            {
                Id = u.Id, Name = u.Name, Email = u.Email, Role = u.Role, IsActive = u.IsActive,
                CreatedAt = u.CreatedAt,
                AgencyId = u is UserAgency ? ((UserAgency)u).AgencyId : null,
                AgencyName = u is UserAgency ? ((UserAgency)u).Agency.Name : null,
                IdentityName = u is Tourist ? ((Tourist)u).UserIdentity.Name : null,
                IdentityDocument = u is Tourist ? ((Tourist)u).UserIdentity.IdentityDocument : null,
                IdentityNationalityCode = u is Tourist ? ((Tourist)u).UserIdentity.NationalityCode : null
            })));
    }
}
