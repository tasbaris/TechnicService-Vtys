using TechnicalService.Models.Identity;

namespace TechnicalService.Models.Entities;

public class ServiceOperation
{
    public int Id { get; set; }

    public int ServiceOrderId { get; set; }

    public int OperationTypeId { get; set; }

    public string PerformedByUserId { get; set; } = string.Empty;

    public string Description { get; set; } = string.Empty;

    public decimal AppliedLaborPrice { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public ServiceOrder ServiceOrder { get; set; } = null!;

    public OperationType OperationType { get; set; } = null!;

    public ApplicationUser PerformedByUser { get; set; } = null!;
}
