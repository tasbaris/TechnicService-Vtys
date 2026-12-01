using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TechnicalService.Constants;
using TechnicalService.Services.Devices;
using TechnicalService.ViewModels.Devices;

namespace TechnicalService.Controllers;

[Authorize(Roles = $"{RoleNames.Admin},{RoleNames.Advisor}")]
public sealed class DevicesController : Controller
{
    private readonly IDeviceService _deviceService;

    public DevicesController(IDeviceService deviceService)
    {
        _deviceService = deviceService;
    }

    [HttpGet]
    public async Task<IActionResult> Index(
        int? customerId = null,
        string? q = null,
        bool? isActive = null,
        int page = 1,
        int pageSize = 10,
        CancellationToken ct = default)
    {
        var model = await _deviceService.GetDevicesAsync(customerId, q, isActive, page, pageSize, ct);
        return View(model);
    }

    [HttpGet]
    public async Task<IActionResult> Details(int id, CancellationToken ct = default)
    {
        var model = await _deviceService.GetDeviceDetailAsync(id, ct);
        if (model is null)
        {
            return NotFound();
        }

        return View(model);
    }

    [HttpGet]
    public async Task<IActionResult> Create(int? customerId = null, CancellationToken ct = default)
    {
        var result = await _deviceService.GetCreateModelAsync(customerId, ct);
        if (result.IsNotFound)
        {
            return NotFound();
        }

        if (!result.Succeeded)
        {
            TempData["ErrorMessage"] = result.ErrorMessage ?? "Cihaz ekleme ekranı açılamadı.";
            return RedirectToAction("Details", "Customers", new { id = customerId });
        }

        return View(result.Value);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(CreateDeviceViewModel input, CancellationToken ct = default)
    {
        if (!ModelState.IsValid)
        {
            await PopulateCreateMetadataAsync(input, ct);
            return View(input);
        }

        var result = await _deviceService.CreateDeviceAsync(input, ct);
        if (!result.Succeeded)
        {
            ModelState.AddModelError(
                result.FieldName ?? string.Empty,
                result.ErrorMessage ?? "Cihaz oluşturulamadı.");
            await PopulateCreateMetadataAsync(input, ct);
            return View(input);
        }

        TempData["SuccessMessage"] = "Cihaz kaydı başarıyla oluşturuldu.";
        return RedirectToAction(nameof(Details), new { id = result.Value });
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id, CancellationToken ct = default)
    {
        var model = await _deviceService.GetDeviceForEditAsync(id, ct);
        if (model is null)
        {
            return NotFound();
        }

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit([FromRoute] int id, EditDeviceViewModel input, CancellationToken ct = default)
    {
        if (id != input.Id)
        {
            return BadRequest();
        }

        if (!ModelState.IsValid)
        {
            var existing = await _deviceService.GetDeviceForEditAsync(id, ct);
            if (existing is null)
            {
                return NotFound();
            }

            RestoreEditMetadata(input, existing);
            return View(input);
        }

        var result = await _deviceService.UpdateDeviceAsync(id, input, ct);
        if (result.IsNotFound)
        {
            return NotFound();
        }

        if (!result.Succeeded)
        {
            var existing = await _deviceService.GetDeviceForEditAsync(id, ct);
            if (existing is null)
            {
                return NotFound();
            }

            RestoreEditMetadata(input, existing);
            ModelState.AddModelError(
                result.FieldName ?? string.Empty,
                result.ErrorMessage ?? "Cihaz güncellenemedi.");
            return View(input);
        }

        TempData["SuccessMessage"] = "Cihaz bilgileri başarıyla güncellendi.";
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Deactivate(int id, string? returnUrl = null, CancellationToken ct = default)
    {
        var result = await _deviceService.SetDeviceActiveStatusAsync(id, false, ct);
        if (result.IsNotFound)
        {
            return NotFound();
        }

        if (result.Succeeded)
        {
            TempData["SuccessMessage"] = "Cihaz pasifleştirildi.";
        }
        else
        {
            TempData["ErrorMessage"] = result.ErrorMessage ?? "Cihaz pasifleştirilemedi.";
        }

        if (!string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl))
        {
            return LocalRedirect(returnUrl);
        }

        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Activate(int id, string? returnUrl = null, CancellationToken ct = default)
    {
        var result = await _deviceService.SetDeviceActiveStatusAsync(id, true, ct);
        if (result.IsNotFound)
        {
            return NotFound();
        }

        if (result.Succeeded)
        {
            TempData["SuccessMessage"] = "Cihaz aktifleştirildi.";
        }
        else
        {
            TempData["ErrorMessage"] = result.ErrorMessage ?? "Cihaz aktifleştirilemedi.";
        }

        if (!string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl))
        {
            return LocalRedirect(returnUrl);
        }

        return RedirectToAction(nameof(Details), new { id });
    }

    private async Task PopulateCreateMetadataAsync(CreateDeviceViewModel model, CancellationToken ct)
    {
        model.AvailableCustomers = await _deviceService.GetActiveCustomerOptionsAsync(ct: ct);
        model.SelectedCustomerName = model.CustomerId > 0
            ? model.AvailableCustomers.FirstOrDefault(c => c.Id == model.CustomerId)?.FullName
            : null;
    }

    private static void RestoreEditMetadata(EditDeviceViewModel model, EditDeviceViewModel existing)
    {
        model.IsActive = existing.IsActive;
        model.HasServiceHistory = existing.HasServiceHistory;
        model.AvailableCustomers = existing.AvailableCustomers;
    }
}
