using TravelAgency.Core;
using TravelAgency.Logic.Request;
using TravelAgency.Logic.Response;

namespace TravelAgency.Logic.Core;

public interface IReactionService
{
    Task<ApiResponse<IdResponse>> CreateReaction(ReactionRequest reaction, UserBasic user);
    Task<ApiResponse> UpdateReaction(Guid id, ReactionRequest reaction, UserBasic user);
    Task<ApiResponse> DeleteReaction(Guid id, UserBasic user);
}