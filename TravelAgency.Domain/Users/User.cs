using System.Text.Json.Serialization;
using TravelAgency.Core;

namespace TravelAgency.Domain.Users;

public class User : Entity, IActivatable
{
    public User(string name, string email, string password, string role)
    {
        Name = name;
        Email = email;
        Password = password;
        Role = role;
    }

    public string Name { get; set; }

    public string Email { get; set; }

    // the hash, never in a response (the queries also refuse to select it)
    [JsonIgnore]
    public string Password { get; set; }

    public string Role { get; set; }

    // an inactive user cannot log in, and their tokens stop working (AccountStatus)
    public bool IsActive { get; set; } = true;

    // when they registered (UTC)
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    // goes in the tokens: raising it (a new email, role or password) ends the sessions already open
    public int SessionVersion { get; set; }
}