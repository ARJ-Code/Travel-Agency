namespace TravelAgency.Core;

public static class Roles
{
    public const string Tourist = "Tourist";
    public const string AdminAgency = "AdminAgency";
    public const string ManagerAgency = "ManagerAgency";
    public const string EmployeeAgency = "EmployeeAgency";
    public const string AdminApp = "AdminApp";
    public const string EmployeeApp = "EmployeeApp";

    public static bool IsAgency(string role) => role is AdminAgency or ManagerAgency or EmployeeAgency;
}