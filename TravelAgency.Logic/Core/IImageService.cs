using TravelAgency.Core;
using TravelAgency.Domain.Images;
using TravelAgency.Logic.Request;

namespace TravelAgency.Logic.Core;

public interface IImageService
{
    Task<ApiResponse<Image>> UploadImage(ImageRequest imageRequest);

    Task<ApiResponse<ICollection<Image>>> GetRandomImages();
}