using TechnicalService.Models.Enums;

namespace TechnicalService.ViewModels.Devices;

public sealed class DeviceServiceHistoryItemViewModel
{
    public int Id { get; init; }

    public string ServiceNumber { get; init; } = string.Empty;

    public ServiceStatus Status { get; init; }

    public string StatusDisplayName { get; init; } = string.Empty;

    public string Complaint { get; init; } = string.Empty;

    public string? Diagnosis { get; init; }

    public string? TechnicianFullName { get; init; }

    public DateTime OpenedAt { get; init; }

    public DateTime? CompletedAt { get; init; }

    public DateTime? DeliveredAt { get; init; }

    public DateTime? CancelledAt { get; init; }
}
