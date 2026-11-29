using TechnicalService.Models.Identity;

namespace TechnicalService.Models.Entities;

public class PartUsage
{
    public int Id { get; set; }

    public int ServiceOrderId { get; set; }

    public int SparePartId { get; set; }

    public string UsedByUserId { get; set; } = string.Empty;

    public int Quantity { get; set; }

    public decimal UnitPriceAtUsage { get; set; }

    public DateTime UsedAt { get; set; } = DateTime.UtcNow;

    public ServiceOrder ServiceOrder { get; set; } = null!;

    public SparePart SparePart { get; set; } = null!;

    public ApplicationUser UsedByUser { get; set; } = null!;

    public StockMovement? StockMovement { get; set; }
}
