using Microsoft.AspNetCore.Identity;
using TechnicalService.Models.Entities;

namespace TechnicalService.Models.Identity;

public class ApplicationUser : IdentityUser
{
    public string FirstName { get; set; } = string.Empty;

    public string LastName { get; set; } = string.Empty;

    public bool IsActive { get; set; } = true;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public ICollection<ServiceOrder> AssignedServiceOrders { get; set; } = new List<ServiceOrder>();

    public ICollection<ServiceOrder> CreatedServiceOrders { get; set; } = new List<ServiceOrder>();

    public ICollection<ServiceOperation> PerformedOperations { get; set; } = new List<ServiceOperation>();

    public ICollection<PartUsage> UsedParts { get; set; } = new List<PartUsage>();

    public ICollection<StockMovement> StockMovements { get; set; } = new List<StockMovement>();

    public ICollection<ServiceStatusHistory> StatusChanges { get; set; } = new List<ServiceStatusHistory>();
}
