namespace TechnicalService.ViewModels.Devices;

public sealed class CustomerOptionViewModel
{
    public int Id { get; init; }

    public string FullName { get; init; } = string.Empty;

    public string Phone { get; init; } = string.Empty;

    public string DisplayText => $"{FullName} ({Phone})";
}
