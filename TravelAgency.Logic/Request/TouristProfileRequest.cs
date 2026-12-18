namespace TravelAgency.Logic.Request;

// PUT /Tourist/me: the data of the tourist. A new email needs the current password.
public class TouristProfileRequest
{
    public string Name { get; set; } = null!;

    public string Email { get; set; } = null!;

    public UserIdentityRequest UserIdentity { get; set; } = null!;

    public string? CurrentPassword { get; set; }
}
