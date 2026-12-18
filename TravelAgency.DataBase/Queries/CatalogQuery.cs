using Microsoft.EntityFrameworkCore;
using TravelAgency.Core;
using TravelAgency.DataBase.Core;

namespace TravelAgency.DataBase.Queries;

// The catalog of the app (cities, places, activities, hotels, flights, excursions, facilities): the
// users of the app, who manage it, see every row; everyone else only the active ones.
public class CatalogQuery<T> : IQueryEntity<T> where T : Entity, IActivatable
{
    private readonly TravelAgencyContext _context;

    public CatalogQuery(TravelAgencyContext context)
    {
        _context = context;
    }

    public Task<ApiResponse<IQueryable<T>>> Get(UserBasic? userBasic)
    {
        var query = _context.Set<T>().AsNoTracking();
        if (userBasic?.Role is not (Roles.AdminApp or Roles.EmployeeApp))
            query = query.Where(x => x.IsActive);

        return Task.FromResult(new ApiResponse<IQueryable<T>>(query));
    }
}
