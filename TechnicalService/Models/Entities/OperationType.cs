namespace TechnicalService.Models.Entities;

public class OperationType
{
    public int Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public string? Description { get; set; }

    public decimal DefaultLaborPrice { get; set; }

    public bool IsActive { get; set; } = true;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public ICollection<ServiceOperation> ServiceOperations { get; set; } = new List<ServiceOperation>();
}
