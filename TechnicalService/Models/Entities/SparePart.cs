namespace TechnicalService.Models.Entities;

public class SparePart
{
    public int Id { get; set; }

    public string PartCode { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    public decimal UnitPrice { get; set; }

    public int StockQuantity { get; set; }

    public int CriticalStockThreshold { get; set; }

    public bool IsActive { get; set; } = true;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public uint RowVersion { get; set; }

    public ICollection<PartUsage> PartUsages { get; set; } = new List<PartUsage>();

    public ICollection<StockMovement> StockMovements { get; set; } = new List<StockMovement>();
}
