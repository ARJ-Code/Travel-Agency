using Microsoft.EntityFrameworkCore;
using TravelAgency.Core;
using TravelAgency.DataBase;
using TravelAgency.Domain;
using TravelAgency.Domain.Users;
using TravelAgency.Logic.Request;

namespace TravelAgency.Logic;

public static class Helpers
{
    // whether the date has not passed yet
    public static bool ValidDate(DateTimeOffset date) => DateTimeOffset.UtcNow <= date;

    public static async Task<List<UserIdentity>> ManageUserIdentity(IEnumerable<UserIdentityRequest> userIdentities,
        TravelAgencyContext context)
    {
        var users = new List<UserIdentity>();

        foreach (var userIdentity in userIdentities)
        {
            var userIdentityDb =
                await context.UserIdentities.FirstOrDefaultAsync(u =>
                    u.IdentityDocument == userIdentity.IdentityDocument && u.NationalityCode == userIdentity.NationalityCode);

            if (userIdentityDb is null)
            {
                var newUser = userIdentity.UserIdentity();
                context.UserIdentities.Add(newUser);
                users.Add(newUser);
            }
            else users.Add(userIdentityDb);
        }

        await context.SaveChangesAsync();

        return users;
    }

    // Points the tourist to the identity of the request. An identity is a person (one per document and
    // nationality) shared by every reserve that names them: the tourist corrects the name of their own,
    // but cannot take the identity of another tourist, nor rename one that reserves already use (409).
    public static async Task<ApiResponse> ChangeTouristIdentity(Tourist tourist, UserIdentityRequest request,
        TravelAgencyContext context)
    {
        var identity = await context.UserIdentities.FirstOrDefaultAsync(u =>
            u.IdentityDocument == request.IdentityDocument && u.NationalityCode == request.NationalityCode);

        if (identity is null)
        {
            identity = request.UserIdentity();
            context.UserIdentities.Add(identity);
        }
        else if (identity.Id == tourist.UserIdentityId)
        {
            identity.Name = request.Name;
            return new ApiResponse();
        }
        else if (await context.Tourists.AnyAsync(t => t.UserIdentityId == identity.Id))
            return new Conflict(Messages.IdentityInUse);
        else if (identity.Name != request.Name)
            return new Conflict(Messages.IdentityOfAnotherPerson);

        tourist.UserIdentity = identity;
        return new ApiResponse();
    }
}