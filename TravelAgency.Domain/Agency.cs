using TravelAgency.Core;
using TravelAgency.Domain.Users;

namespace TravelAgency.Domain;

public class Agency : Entity, IActivatable
{
    public Agency(string name, long faxNumber, string address)
    {
        Name = name;
        FaxNumber = faxNumber;
        Address = address;
    }

    public string Name { get; set; }

    public long FaxNumber { get; set; }

    public string Address { get; set; }

    // when it was created (UTC)
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    // an inactive agency blocks all its users and its offers are not sold
    public bool IsActive { get; set; } = true;

    public ICollection<UserAgency> Users { get; set; } = null!;

    public UserAgency Admin()
    {
        return Users.First(u => u.Role == Roles.AdminAgency);
    }

    public ICollection<UserAgency> Managers()
    {
        return Users.Where(u => u.Role == Roles.ManagerAgency).ToList();
    }

    public ICollection<UserAgency> Employees()
    {
        return Users.Where(u => u.Role == Roles.EmployeeAgency).ToList();
    }
}