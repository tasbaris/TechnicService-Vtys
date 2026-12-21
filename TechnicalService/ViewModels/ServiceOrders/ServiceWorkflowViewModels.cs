using System.ComponentModel.DataAnnotations;
using TechnicalService.Models.Enums;
namespace TechnicalService.ViewModels.ServiceOrders;

public sealed class AssignTechnicianInput
{
    [Required(ErrorMessage = "Teknisyen seçin.")] public string TechnicianId { get; set; } = "";
}
public sealed class DiagnosisInput
{
    [Required(ErrorMessage = "Arıza tespiti girin."), StringLength(4000, ErrorMessage = "Arıza tespiti en fazla 4000 karakter olabilir.")] public string Diagnosis { get; set; } = "";
}
public sealed class AddOperationInput
{
    [Range(1, int.MaxValue, ErrorMessage = "İşlem türü seçin.")] public int OperationTypeId { get; set; }
    [Required(ErrorMessage = "İşlem açıklamasını girin."), StringLength(1000, ErrorMessage = "Açıklama en fazla 1000 karakter olabilir.")] public string Description { get; set; } = "";
    [Range(typeof(decimal), "0", "9999999999.99", ParseLimitsInInvariantCulture = true, ErrorMessage = "Geçerli, negatif olmayan bir işçilik ücreti girin.")]
    public decimal? AppliedLaborPrice { get; set; }
}
public sealed class ChangeStatusInput
{
    [EnumDataType(typeof(ServiceStatus), ErrorMessage = "Geçerli bir durum seçin.")] public ServiceStatus Status { get; set; }
    [StringLength(1000, ErrorMessage = "Not en fazla 1000 karakter olabilir.")] public string? Note { get; set; }
}
public sealed record TechnicianOption(string Id, string Name);
public sealed record OperationOption(int Id, string Name, decimal DefaultLaborPrice);
public sealed record LaborItem(string Name, string Description, decimal Price, DateTime CreatedAt);
public sealed record StatusHistoryItem(ServiceStatus? PreviousStatus, ServiceStatus NewStatus, string ChangedByUserId, DateTime ChangedAt, string? Note)
{
    public string? ChangedByName { get; init; }
}
public sealed class ServiceOrderDetailViewModel
{
    public UsePartInput Part { get; set; } = new();
    public IReadOnlyList<PartOption> AvailableParts { get; set; } = [];
    public IReadOnlyList<UsedPartItem> UsedParts { get; set; } = [];
    public decimal? DurationHours { get; set; }
    public bool CanComplete { get; set; }
    public bool CanDeliver { get; set; }
    public DateTime? CompletedAt { get; set; }
    public DateTime? DeliveredAt { get; set; }
    public int Id { get; set; }
    public int CustomerId { get; set; }
    public int DeviceId { get; set; }
    public string? SerialNumber { get; set; }
    public string? TechnicianName { get; set; }
    public bool IsAssignable => CanAssign;
    public IReadOnlyList<TechnicianOption> AvailableTechnicians => Technicians;
    public string ServiceNumber { get; set; } = "";
    public string CustomerName { get; set; } = "";
    public string DeviceName { get; set; } = "";
    public string Complaint { get; set; } = "";
    public string? Diagnosis { get; set; }
    public string? TechnicianId { get; set; }
    public ServiceStatus Status { get; set; }
    public DateTime OpenedAt { get; set; }
    public bool CanAssign { get; set; }
    public IReadOnlyList<TechnicianOption> Technicians { get; set; } = [];
    public IReadOnlyList<OperationOption> OperationTypes { get; set; } = [];
    public IReadOnlyList<LaborItem> Operations { get; set; } = [];
    public IReadOnlyList<StatusHistoryItem> History { get; set; } = [];
    public IReadOnlyList<ServiceStatus> AllowedStatuses { get; set; } = [];
    public decimal LaborTotal { get; set; }
    public decimal PartsTotal { get; set; }
    public decimal Total => LaborTotal + PartsTotal;
    public AssignTechnicianInput Assignment { get; set; } = new();
    public DiagnosisInput DiagnosisForm { get; set; } = new();
    public AddOperationInput Operation { get; set; } = new();
    public ChangeStatusInput Transition { get; set; } = new();
}

public sealed class UsePartInput
{
    [Range(1, int.MaxValue, ErrorMessage = "Parça seçin.")] public int SparePartId { get; set; }
    [Range(1, int.MaxValue, ErrorMessage = "Parça miktarı en az 1 olmalıdır.")] public int Quantity { get; set; } = 1;
}
public sealed record PartOption(int Id, string Name, int StockQuantity, decimal UnitPrice);
public sealed record UsedPartItem(string Name, int Quantity, decimal UnitPrice, DateTime UsedAt);
