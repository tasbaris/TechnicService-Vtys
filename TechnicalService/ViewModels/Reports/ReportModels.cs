using System.ComponentModel.DataAnnotations;
namespace TechnicalService.ViewModels.Reports;

public sealed class ReportFilter : IValidatableObject
{
    public DateOnly? From { get; set; }
    public DateOnly? To { get; set; }
    [Range(1,int.MaxValue)] public int? CustomerId { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 25;
    public IEnumerable<ValidationResult> Validate(ValidationContext context)
    {
        if (From > To) yield return new("Başlangıç tarihi bitişten sonra olamaz.", [nameof(To)]);
    }
}
public sealed record ReportPage<T>(IReadOnlyList<T> Items, ReportFilter Filter, int TotalCount)
{
    public int TotalPages => (int)Math.Ceiling(TotalCount / (double)Math.Max(1,Filter.PageSize));
}
public sealed class OpenServiceRow
{
    public int ServiceOrderId { get; set; }
    public string ServiceNumber { get; set; } = "";
    public int CustomerId { get; set; }
    public string CustomerName { get; set; } = "";
    public string DeviceName { get; set; } = "";
    public string? TechnicianId { get; set; }
    public string? TechnicianName { get; set; }
    public string Status { get; set; } = "";
    public DateTime OpenedAt { get; set; }
}
public sealed class WorkloadRow
{
    public string TechnicianId { get; set; } = "";
    public string TechnicianName { get; set; } = "";
    public int OpenCount { get; set; }
}
public sealed class LowStockRow
{
    public int SparePartId { get; set; }
    public string PartCode { get; set; } = "";
    public string Name { get; set; } = "";
    public int StockQuantity { get; set; }
    public int CriticalStockThreshold { get; set; }
    public decimal UnitPrice { get; set; }
}
public sealed class CustomerHistoryRow
{
    public int ServiceOrderId { get; set; }
    public string ServiceNumber { get; set; } = "";
    public int CustomerId { get; set; }
    public string CustomerName { get; set; } = "";
    public int DeviceId { get; set; }
    public string DeviceName { get; set; } = "";
    public string Status { get; set; } = "";
    public DateTime OpenedAt { get; set; }
    public DateTime? CompletedAt { get; set; }
    public DateTime? DeliveredAt { get; set; }
    public decimal Total { get; set; }
}
public sealed class MonthlyTotalRow
{
    public DateOnly Month { get; set; }
    public int CompletedCount { get; set; }
    public decimal Total { get; set; }
}
public sealed class MaskedCustomerRow
{
    public int CustomerId { get; set; }
    public string CustomerName { get; set; } = "";
    public bool IsActive { get; set; }
    public string MaskedPhone { get; set; } = "";
    public string? MaskedEmail { get; set; }
}
