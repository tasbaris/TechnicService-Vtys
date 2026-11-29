namespace TechnicalService.Constants;

public static class RoleNames
{
    public const string Admin = "Admin";
    public const string Advisor = "Advisor";
    public const string Technician = "Technician";

    public static readonly IReadOnlyList<string> All = [Admin, Advisor, Technician];
}
