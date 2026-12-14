using Microsoft.EntityFrameworkCore;
using TravelAgency.DataBase;
using TravelAgency.Domain;
using TravelAgency.Logic.Request;

namespace TravelAgency.Logic;

public static class Helpers
{
    public static bool ValidDate(long date)
    {
        var dateTimeOffset = DateTimeOffset.FromUnixTimeMilliseconds(date);
        var dateTime = dateTimeOffset.DateTime;

        return DateTime.UtcNow <= dateTime;
    }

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