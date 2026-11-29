using System.ComponentModel.DataAnnotations;

namespace TechnicalService.ViewModels.Users;

public sealed class AssignRoleViewModel
{
    [Required(ErrorMessage = "Kullanıcı bilgisi zorunludur.")]
    public string UserId { get; set; } = string.Empty;

    [Required(ErrorMessage = "Rol seçimi zorunludur.")]
    public string Role { get; set; } = string.Empty;
}
