using TravelAgency.Core;
using TravelAgency.Logic.Request;
using TravelAgency.Logic.Response;

namespace TravelAgency.Logic.Core;

public interface IPackageService
{
    Task<ApiResponse<IdResponse>> Republish(Guid id, RepublishPackageRequest request, UserBasic user);

    Task<ApiResponse<IdResponse>>
        CreatePackage(PackageRequest request, UserBasic userBasic, Guid? singleOfferId = null);

    Task<ApiResponse> UpdatePackage(Guid id, PackageRequest request, UserBasic userBasic);

    Task<ApiResponse> RemovePackage(Guid id, UserBasic userBasic);

    Task<ApiResponse> SetActive(Guid id, bool isActive, UserBasic userBasic);
}