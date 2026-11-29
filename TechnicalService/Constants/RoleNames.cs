namespace TechnicalService.Constants;

public static class RoleNames
{
    public const string Admin = "Admin";
    public const string Advisor = "Advisor";
    public const string Technician = "Technician";

    public static readonly IReadOnlyList<string> All = [Admin, Advisor, Technician];

    public static bool IsValid(string? role) =>
        !string.IsNullOrWhiteSpace(role) && All.Contains(role, StringComparer.Ordinal);

    public static string GetDisplayName(string? role) => role switch
    {
        Admin => "Yönetici",
        Advisor => "Servis Danışmanı",
        Technician => "Teknisyen",
        _ => role ?? "-"
    };
}
