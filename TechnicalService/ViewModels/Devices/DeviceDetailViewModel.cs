namespace TechnicalService.ViewModels.Devices;

public sealed class DeviceDetailViewModel
{
    public int Id { get; init; }

    public int CustomerId { get; init; }

    public string CustomerFullName { get; init; } = string.Empty;

    public string CustomerPhone { get; init; } = string.Empty;

    public bool CustomerIsActive { get; init; }

    public string DeviceType { get; init; } = string.Empty;

    public string Brand { get; init; } = string.Empty;

    public string Model { get; init; } = string.Empty;

    public string? SerialNumber { get; init; }

    public bool IsActive { get; init; }

    public DateTime CreatedAt { get; init; }

    public int TotalServiceOrderCount { get; init; }

    public int OpenServiceOrderCount { get; init; }

    public IReadOnlyList<DeviceServiceHistoryItemViewModel> ServiceOrders { get; init; } = [];
}
