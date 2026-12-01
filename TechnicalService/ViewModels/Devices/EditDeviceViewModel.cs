using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace TechnicalService.ViewModels.Devices;

public sealed class EditDeviceViewModel
{
    [Range(1, int.MaxValue, ErrorMessage = "Geçersiz cihaz kimliği.")]
    public int Id { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Müşteri seçimi zorunludur.")]
    [Display(Name = "Müşteri")]
    public int CustomerId { get; set; }

    [Required(ErrorMessage = "Cihaz türü zorunludur.")]
    [StringLength(80, ErrorMessage = "Cihaz türü en fazla 80 karakter olabilir.")]
    [RegularExpression(@".*\S.*", ErrorMessage = "Cihaz türü yalnızca boşluk karakterlerinden oluşamaz.")]
    [Display(Name = "Cihaz Türü")]
    public string DeviceType { get; set; } = string.Empty;

    [Required(ErrorMessage = "Marka zorunludur.")]
    [StringLength(80, ErrorMessage = "Marka en fazla 80 karakter olabilir.")]
    [RegularExpression(@".*\S.*", ErrorMessage = "Marka yalnızca boşluk karakterlerinden oluşamaz.")]
    [Display(Name = "Marka")]
    public string Brand { get; set; } = string.Empty;

    [Required(ErrorMessage = "Model zorunludur.")]
    [StringLength(120, ErrorMessage = "Model en fazla 120 karakter olabilir.")]
    [RegularExpression(@".*\S.*", ErrorMessage = "Model yalnızca boşluk karakterlerinden oluşamaz.")]
    [Display(Name = "Model")]
    public string Model { get; set; } = string.Empty;

    [StringLength(100, ErrorMessage = "Seri numarası en fazla 100 karakter olabilir.")]
    [Display(Name = "Seri Numarası")]
    public string? SerialNumber { get; set; }

    [BindNever]
    public bool IsActive { get; set; } = true;

    [BindNever]
    public bool HasServiceHistory { get; set; }

    [BindNever]
    public IReadOnlyList<CustomerOptionViewModel> AvailableCustomers { get; set; } = [];
}
