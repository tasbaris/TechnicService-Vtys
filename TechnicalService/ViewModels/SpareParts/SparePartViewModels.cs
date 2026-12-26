using System.ComponentModel.DataAnnotations;
using TechnicalService.Models.Enums;

namespace TechnicalService.ViewModels.SpareParts;

public sealed class SparePartInput
{
    [Required(ErrorMessage = "Parça kodu girin.")]
    [StringLength(50, ErrorMessage = "Parça kodu en fazla 50 karakter olabilir.")]
    public string PartCode { get; set; } = "";

    [Required(ErrorMessage = "Parça adı girin.")]
    [StringLength(200, ErrorMessage = "Parça adı en fazla 200 karakter olabilir.")]
    public string Name { get; set; } = "";

    [Range(typeof(decimal), "0", "9999999999.99", ParseLimitsInInvariantCulture = true,
        ErrorMessage = "Geçerli, negatif olmayan bir birim fiyat girin.")]
    public decimal UnitPrice { get; set; }

    [Range(0, int.MaxValue, ErrorMessage = "Kritik stok eşiği negatif olamaz.")]
    public int CriticalStockThreshold { get; set; }

    public bool IsActive { get; set; } = true;
}

public sealed class StockEntryInput
{
    [Range(1, int.MaxValue, ErrorMessage = "Stok giriş miktarı en az 1 olmalıdır.")]
    public int Quantity { get; set; }

    [StringLength(500, ErrorMessage = "Not en fazla 500 karakter olabilir.")]
    public string? Note { get; set; }
}

public sealed record SparePartListItem(int Id, string PartCode, string Name, decimal UnitPrice,
    int StockQuantity, int CriticalStockThreshold, bool IsActive)
{
    public bool IsCritical => IsActive && StockQuantity <= CriticalStockThreshold;
}

public sealed record StockMovementItem(StockMovementType MovementType, int QuantityChange,
    string PerformedByName, DateTime CreatedAt, string? Note);

public sealed class SparePartDetailViewModel
{
    public required SparePartListItem Part { get; init; }
    public IReadOnlyList<StockMovementItem> Movements { get; init; } = [];
    public StockEntryInput Entry { get; set; } = new() { Quantity = 1 };
}

public sealed record SparePartPage(
    IReadOnlyList<SparePartListItem> Items, string? SearchTerm, bool? IsActiveFilter,
    int CurrentPage, int PageSize, int TotalCount, int TotalPages, int CriticalCount);
