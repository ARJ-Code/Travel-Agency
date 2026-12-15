namespace TravelAgency.Logic.Request;

// PATCH .../activation: switches an entity on or off. Nullable so that a body without it is a 400,
// not a deactivation.
public class ActivationRequest
{
    public bool? IsActive { get; set; }
}
