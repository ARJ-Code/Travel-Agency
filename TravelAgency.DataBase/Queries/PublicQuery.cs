using Microsoft.EntityFrameworkCore;
using TravelAgency.Core;
using TravelAgency.DataBase.Core;

namespace TravelAgency.DataBase.Queries;

public class PublicQuery<T> : IQueryEntity<T> where T : Entity
{
    private readonly TravelAgencyContext _context;

    public PublicQuery(TravelAgencyContext context)
    {
        _context = context;
    }

    public Task<ApiResponse<IQueryable<T>>> Get(UserBasic? _)
    {
        return Task.FromResult(new ApiResponse<IQueryable<T>>(_context.Set<T>().AsNoTracking()));
    }
}