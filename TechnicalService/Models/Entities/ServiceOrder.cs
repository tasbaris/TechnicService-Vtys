using TechnicalService.Models.Enums;
using TechnicalService.Models.Identity;

namespace TechnicalService.Models.Entities;

public class ServiceOrder
{
    public int Id { get; set; }

    public string ServiceNumber { get; set; } = null!;

    public int DeviceId { get; set; }

    public string? TechnicianId { get; set; }

    public string CreatedByUserId { get; set; } = string.Empty;

    public string Complaint { get; set; } = string.Empty;

    public string? Diagnosis { get; set; }

    public string? CancellationReason { get; set; }

    public ServiceStatus Status { get; set; } = ServiceStatus.Accepted;

    public DateTime OpenedAt { get; set; } = DateTime.UtcNow;

    public DateTime? CompletedAt { get; set; }

    public DateTime? DeliveredAt { get; set; }

    public DateTime? CancelledAt { get; set; }

    public uint RowVersion { get; set; }

    public Device Device { get; set; } = null!;

    public ApplicationUser? Technician { get; set; }

    public ApplicationUser CreatedByUser { get; set; } = null!;

    public ICollection<ServiceOperation> ServiceOperations { get; set; } = new List<ServiceOperation>();

    public ICollection<PartUsage> PartUsages { get; set; } = new List<PartUsage>();

    public ICollection<ServiceStatusHistory> StatusHistories { get; set; } = new List<ServiceStatusHistory>();
}
