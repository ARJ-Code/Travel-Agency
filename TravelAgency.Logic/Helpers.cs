using Microsoft.EntityFrameworkCore;
using TravelAgency.DataBase;
using TravelAgency.Domain;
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
                    u.IdentityDocument == userIdentity.IdentityDocument && u.Nationality == userIdentity.Nationality);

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
}