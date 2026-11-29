using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using TechnicalService.Constants;
using TechnicalService.Models.Identity;
using TechnicalService.Services.Users;
using TechnicalService.ViewModels.Users;

namespace TechnicalService.Controllers;

[Authorize(Roles = RoleNames.Admin)]
public sealed class UsersController : Controller
{
    private readonly IUserManagementService _userManagementService;
    private readonly UserManager<ApplicationUser> _userManager;

    public UsersController(
        IUserManagementService userManagementService,
        UserManager<ApplicationUser> userManager)
    {
        _userManagementService = userManagementService;
        _userManager = userManager;
    }

    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        var users = await _userManagementService.GetAllUsersAsync(ct);
        ViewData["CurrentUserId"] = _userManager.GetUserId(User);
        return View(users);
    }

    [HttpGet]
    public IActionResult Create()
    {
        return View(new CreateUserViewModel());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(CreateUserViewModel model, CancellationToken ct)
    {
        if (!ModelState.IsValid)
        {
            model.Password = string.Empty;
            return View(model);
        }

        var result = await _userManagementService.CreateUserAsync(model, ct);
        if (!result.Succeeded)
        {
            ModelState.AddModelError(
                result.FieldName ?? string.Empty,
                result.ErrorMessage ?? "Kullanıcı oluşturulamadı.");
            model.Password = string.Empty;
            return View(model);
        }

        TempData["SuccessMessage"] = "Kullanıcı başarıyla oluşturuldu.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AssignRole(AssignRoleViewModel model, CancellationToken ct)
    {
        if (!ModelState.IsValid)
        {
            TempData["ErrorMessage"] = "Geçersiz rol güncelleme isteği.";
            return RedirectToAction(nameof(Index));
        }

        var currentUserId = _userManager.GetUserId(User) ?? string.Empty;
        var result = await _userManagementService.AssignRoleAsync(model.UserId, model.Role, currentUserId, ct);

        if (result.Succeeded)
        {
            TempData["SuccessMessage"] = "Kullanıcı rolü başarıyla güncellendi.";
        }
        else
        {
            TempData["ErrorMessage"] = result.ErrorMessage ?? "Kullanıcı rolü güncellenemedi.";
        }

        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Deactivate(string id, CancellationToken ct)
    {
        var currentUserId = _userManager.GetUserId(User) ?? string.Empty;
        var result = await _userManagementService.SetUserActiveStatusAsync(id, false, currentUserId, ct);

        if (result.Succeeded)
        {
            TempData["SuccessMessage"] = "Kullanıcı pasifleştirildi.";
        }
        else
        {
            TempData["ErrorMessage"] = result.ErrorMessage ?? "Kullanıcı pasifleştirilemedi.";
        }

        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Activate(string id, CancellationToken ct)
    {
        var currentUserId = _userManager.GetUserId(User) ?? string.Empty;
        var result = await _userManagementService.SetUserActiveStatusAsync(id, true, currentUserId, ct);

        if (result.Succeeded)
        {
            TempData["SuccessMessage"] = "Kullanıcı aktifleştirildi.";
        }
        else
        {
            TempData["ErrorMessage"] = result.ErrorMessage ?? "Kullanıcı aktifleştirilemedi.";
        }

        return RedirectToAction(nameof(Index));
    }
}
