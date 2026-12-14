using Microsoft.EntityFrameworkCore;
using Travel_Agency_Core;
using Travel_Agency_DataBase;
using Travel_Agency_Domain.Reactions;
using Travel_Agency_Logic.Core;
using Travel_Agency_Logic.Request;
using Travel_Agency_Logic.Response;

namespace Travel_Agency_Logic.Reactions;

public class ReactionService : IReactionService
{
    private readonly TravelAgencyContext _context;

    public ReactionService(TravelAgencyContext context)
    {
        _context = context;
    }

    public async Task<ApiResponse<IdResponse>> CreateReaction(ReactionRequest reaction, UserBasic user)
    {
        if (!CheckPermissions(user))
            return new Unauthorized<IdResponse>("You don't have permissions");

        var offer = await _context.Offers.FindAsync(reaction.OfferId);
        if (offer is null)
            return new NotFound<IdResponse>("Offer not found");

        var exists = await _context.Reactions
            .AnyAsync(r => r.OfferId == reaction.OfferId && r.TouristId == user.Id);
        if (exists)
            return new Conflict<IdResponse>("Reaction already exists");

        var entity = reaction.Reaction(user.Id);
        _context.Reactions.Add(entity);
        await _context.SaveChangesAsync();

        return new ApiResponse<IdResponse>(new IdResponse { Id = entity.Id });
    }

    // only the state changes: a reaction stays on its offer
    public async Task<ApiResponse> UpdateReaction(Guid id, ReactionRequest reaction, UserBasic user)
    {
        var check = await OwnReaction(id, user);
        if (!check.Ok) return check.ConvertApiResponse();

        var entity = check.Value!;
        entity.ReactionState = reaction.ReactionState;
        await _context.SaveChangesAsync();

        return new ApiResponse();
    }

    public async Task<ApiResponse> DeleteReaction(Guid id, UserBasic user)
    {
        var check = await OwnReaction(id, user);
        if (!check.Ok) return check.ConvertApiResponse();

        _context.Reactions.Remove(check.Value!);
        await _context.SaveChangesAsync();

        return new ApiResponse();
    }

    private async Task<ApiResponse<Reaction>> OwnReaction(Guid id, UserBasic user)
    {
        if (!CheckPermissions(user))
            return new Unauthorized<Reaction>("You don't have permissions");

        var reaction = await _context.Reactions.FindAsync(id);
        if (reaction is null)
            return new NotFound<Reaction>("Reaction not found");

        if (reaction.TouristId != user.Id)
            return new Unauthorized<Reaction>("You don't have permissions");

        return new ApiResponse<Reaction>(reaction);
    }

    private static bool CheckPermissions(UserBasic user)
    {
        return user.Role == Roles.Tourist;
    }
}