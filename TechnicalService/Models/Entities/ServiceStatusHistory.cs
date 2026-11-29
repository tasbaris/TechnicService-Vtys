using TechnicalService.Models.Enums;
using TechnicalService.Models.Identity;

namespace TechnicalService.Models.Entities;

public class ServiceStatusHistory
{
    public int Id { get; set; }

    public int ServiceOrderId { get; set; }

    public ServiceStatus? PreviousStatus { get; set; }

    public ServiceStatus NewStatus { get; set; }

    public string ChangedByUserId { get; set; } = string.Empty;

    public string? Note { get; set; }

    public DateTime ChangedAt { get; set; } = DateTime.UtcNow;

    public ServiceOrder ServiceOrder { get; set; } = null!;

    public ApplicationUser ChangedByUser { get; set; } = null!;
}
