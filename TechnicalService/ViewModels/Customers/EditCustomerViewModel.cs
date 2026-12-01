using System.ComponentModel.DataAnnotations;

namespace TechnicalService.ViewModels.Customers;

public sealed class EditCustomerViewModel
{
    [Range(1, int.MaxValue, ErrorMessage = "Geçersiz müşteri kimliği.")]
    public int Id { get; set; }

    [Required(ErrorMessage = "Ad zorunludur.")]
    [StringLength(100, ErrorMessage = "Ad en fazla 100 karakter olabilir.")]
    [RegularExpression(@".*\S.*", ErrorMessage = "Ad yalnızca boşluk karakterlerinden oluşamaz.")]
    [Display(Name = "Ad")]
    public string FirstName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Soyad zorunludur.")]
    [StringLength(100, ErrorMessage = "Soyad en fazla 100 karakter olabilir.")]
    [RegularExpression(@".*\S.*", ErrorMessage = "Soyad yalnızca boşluk karakterlerinden oluşamaz.")]
    [Display(Name = "Soyad")]
    public string LastName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Telefon numarası zorunludur.")]
    [StringLength(20, ErrorMessage = "Telefon numarası en fazla 20 karakter olabilir.")]
    [RegularExpression(@"^\+?[0-9][0-9\s\-\(\)]{6,19}$", ErrorMessage = "Geçerli bir telefon numarası giriniz.")]
    [Display(Name = "Telefon")]
    public string Phone { get; set; } = string.Empty;

    [EmailAddress(ErrorMessage = "Geçerli bir e-posta adresi giriniz.")]
    [StringLength(256, ErrorMessage = "E-posta en fazla 256 karakter olabilir.")]
    [Display(Name = "E-posta")]
    public string? Email { get; set; }

    public bool IsActive { get; set; } = true;
}
