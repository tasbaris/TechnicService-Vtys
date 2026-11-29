using TechnicalService.Models.Enums;
using TechnicalService.Models.Identity;

namespace TechnicalService.Models.Entities;

public class StockMovement
{
    public int Id { get; set; }

    public int SparePartId { get; set; }

    public int? PartUsageId { get; set; }

    public StockMovementType MovementType { get; set; }

    public int QuantityChange { get; set; }

    public string PerformedByUserId { get; set; } = string.Empty;

    public string? Note { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public SparePart SparePart { get; set; } = null!;

    public PartUsage? PartUsage { get; set; }

    public ApplicationUser PerformedByUser { get; set; } = null!;
}
