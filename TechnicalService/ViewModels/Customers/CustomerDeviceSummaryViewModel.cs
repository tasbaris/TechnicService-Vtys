namespace TechnicalService.ViewModels.Customers;

public sealed class CustomerDeviceSummaryViewModel
{
    public int Id { get; init; }

    public string DeviceType { get; init; } = string.Empty;

    public string Brand { get; init; } = string.Empty;

    public string Model { get; init; } = string.Empty;

    public string? SerialNumber { get; init; }

    public bool IsActive { get; init; }

    public int ServiceOrderCount { get; init; }

    public DateTime CreatedAt { get; init; }
}
