namespace TravelAgency.Logic.Request;

// PUT /UserAgency/{id}: the data of a manager or employee of the agency, by its admin
public class UserAgencyRequest
{
    public string Name { get; set; } = null!;

    public string Email { get; set; } = null!;

    // EmployeeAgency or ManagerAgency
    public string Role { get; set; } = null!;
}
