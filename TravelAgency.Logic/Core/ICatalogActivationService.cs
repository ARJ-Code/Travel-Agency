using TravelAgency.Core;

namespace TravelAgency.Logic.Core;

// Activates and deactivates an entity of the catalog of the app (only its users manage it).
public interface ICatalogActivationService<T> where T : Entity, IActivatable
{
    Task<ApiResponse> SetActive(Guid id, bool isActive, UserBasic user);
}
