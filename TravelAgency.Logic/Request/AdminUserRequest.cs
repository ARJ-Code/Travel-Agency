namespace TravelAgency.Logic.Request;

// PUT /AdminUser/{id}: the data of a user, by the users of the app. The role only for the managers and
// employees of an agency (between them), the identity only for tourists; null keeps them.
public class AdminUserRequest
{
    public string Name { get; set; } = null!;

    public string Email { get; set; } = null!;

    public string? Role { get; set; }

    public UserIdentityRequest? UserIdentity { get; set; }
}

// POST /AdminUser/{id}/password: a new password for the user
public class AdminPasswordRequest
{
    public string Password { get; set; } = null!;
}
