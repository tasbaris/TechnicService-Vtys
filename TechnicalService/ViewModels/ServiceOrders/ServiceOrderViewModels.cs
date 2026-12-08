using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using TechnicalService.Models.Enums;
namespace TechnicalService.ViewModels.ServiceOrders;

public sealed class CreateServiceOrderViewModel
{
    [Range(1, int.MaxValue, ErrorMessage = "Cihaz seçiniz.")]
    public int DeviceId { get; set; }
    [Required(ErrorMessage = "Şikâyet giriniz."), StringLength(2000)]
    public string Complaint { get; set; } = "";
    [BindNever] public IReadOnlyList<DeviceOption> AvailableDevices { get; set; } = [];
}
public sealed record DeviceOption(int Id, string DisplayText);
public sealed class ServiceOrderFilter : IValidatableObject
{
    public string? ServiceNumber { get; set; }
    [EnumDataType(typeof(ServiceStatus))] public ServiceStatus? Status { get; set; }
    public DateOnly? From { get; set; }
    public DateOnly? To { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 10;
    public IEnumerable<ValidationResult> Validate(ValidationContext context)
    {
        if (From > To) yield return new ValidationResult("Başlangıç tarihi bitişten sonra olamaz.", [nameof(To)]);
    }
}
public sealed class ServiceOrderListViewModel
{
    public ServiceOrderFilter Filter { get; set; } = new();
    public IReadOnlyList<ServiceOrderListItem> Items { get; set; } = [];
    public int TotalCount { get; set; }
    public int TotalPages => (int)Math.Ceiling(TotalCount / (double)Math.Max(1, Filter.PageSize));
}
public sealed record ServiceOrderListItem(int Id, string ServiceNumber, string CustomerName,
    string DeviceName, string? TechnicianName, ServiceStatus Status, DateTime OpenedAt);

public sealed class ServiceOrderDetailViewModel
{
    public int Id { get; init; }
    public string ServiceNumber { get; init; } = "";
    public string CustomerName { get; init; } = "";
    public int CustomerId { get; init; }
    public string DeviceName { get; init; } = "";
    public int DeviceId { get; init; }
    public string? SerialNumber { get; init; }
    public string Complaint { get; init; } = "";
    public string? Diagnosis { get; init; }
    public ServiceStatus Status { get; init; }
    public DateTime OpenedAt { get; init; }
    public string? TechnicianId { get; init; }
    public string? TechnicianName { get; init; }
    public bool IsAssignable { get; init; }
    public IReadOnlyList<TechnicianOption> AvailableTechnicians { get; set; } = [];
    public IReadOnlyList<ServiceOrderOperationItem> Operations { get; init; } = [];
}

public sealed record TechnicianOption(string Id, string Name);
public sealed record ServiceOrderOperationItem(string Name, string Description, DateTime CreatedAt);

public sealed class AssignTechnicianViewModel
{
    [Required(ErrorMessage = "Teknisyen seçin.")]
    public string TechnicianId { get; set; } = "";
}
