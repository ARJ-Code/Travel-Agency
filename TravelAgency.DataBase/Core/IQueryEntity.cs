using TravelAgency.Core;

namespace TravelAgency.DataBase.Core;

public interface IQueryEntity<TEntity> where TEntity : Entity
{
    Task<ApiResponse<IQueryable<TEntity>>> Get(UserBasic? userBasic);
}