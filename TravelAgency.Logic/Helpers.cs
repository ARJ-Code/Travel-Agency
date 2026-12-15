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

    // The identities are shared by every reserve that names the same person, so they are never edited:
    // a person with another name, document or nationality is another identity.
    public static async Task<List<UserIdentity>> ManageUserIdentity(IEnumerable<UserIdentityRequest> userIdentities,
        TravelAgencyContext context)
    {
        var users = new List<UserIdentity>();

        foreach (var userIdentity in userIdentities)
        {
            var userIdentityDb =
                await context.UserIdentities.FirstOrDefaultAsync(u =>
                    u.IdentityDocument == userIdentity.IdentityDocument && u.Nationality == userIdentity.Nationality &&
                    u.Name == userIdentity.Name);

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

    // Points the tourist to the identity of the request (saving it if it is new); another tourist cannot
    // have the same one (409). Past reserves keep the identity they had.
    public static async Task<ApiResponse> ChangeTouristIdentity(Tourist tourist, UserIdentityRequest request,
        TravelAgencyContext context)
    {
        var identity = (await ManageUserIdentity(new[] { request }, context))[0];
        if (identity.Id == tourist.UserIdentityId) return new ApiResponse();

        if (await context.Tourists.AnyAsync(t => t.UserIdentityId == identity.Id && t.Id != tourist.Id))
            return new Conflict(Messages.IdentityInUse);

        tourist.UserIdentityId = identity.Id;
        return new ApiResponse();
    }
}