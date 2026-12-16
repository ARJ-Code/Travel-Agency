namespace TravelAgency.Logic.Response;

public record IdentityResponse(Guid Id, string Name, string IdentityDocument, string NationalityCode);

// GET and PUT /Tourist/me. PUT also returns a new token (with the new name), which the client must use:
// a new email ends the sessions open until then.
public class TouristProfileResponse
{
    public Guid Id { get; set; }

    public string Name { get; set; } = null!;

    public string Email { get; set; } = null!;

    public IdentityResponse UserIdentity { get; set; } = null!;

    public string? Token { get; set; }
}
