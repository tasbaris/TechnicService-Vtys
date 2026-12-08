using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TechnicalService.Constants;
using TechnicalService.Services.ServiceOrders;
using TechnicalService.ViewModels.ServiceOrders;
namespace TechnicalService.Controllers;

[Authorize(Roles = "Admin,Advisor,Technician")]
public sealed class ServiceOrdersController(ServiceOrderService service) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(ServiceOrderFilter filter, CancellationToken ct)
    {
        if (!ModelState.IsValid) return View(new ServiceOrderListViewModel { Filter = filter });
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId)) return Forbid();
        var unrestricted = User.IsInRole(RoleNames.Admin) || User.IsInRole(RoleNames.Advisor);
        return View(await service.ListAsync(filter, unrestricted ? null : userId, ct));
    }

    [HttpGet, Authorize(Roles = "Admin,Advisor")]
    public async Task<IActionResult> Create(int? deviceId, CancellationToken ct)
    {
        var model = new CreateServiceOrderViewModel { DeviceId = deviceId ?? 0 };
        await service.PopulateAsync(model, ct);
        if (deviceId.HasValue && !model.AvailableDevices.Any(d => d.Id == deviceId))
            ModelState.AddModelError(nameof(model.DeviceId), "Aktif bir müşteriye ait aktif cihaz seçiniz.");
        return View(model);
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = "Admin,Advisor")]
    public async Task<IActionResult> Create(CreateServiceOrderViewModel input, CancellationToken ct)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId)) return Forbid();
        if (ModelState.IsValid)
        {
            var result = await service.CreateAsync(input, userId, ct);
            if (result.Succeeded)
            {
                TempData["SuccessMessage"] = $"Servis oluşturuldu: {result.Value}";
                return RedirectToAction(nameof(Index), new { serviceNumber = result.Value });
            }
            ModelState.AddModelError(result.FieldName ?? "", result.ErrorMessage!);
        }
        await service.PopulateAsync(input, ct);
        return View(input);
    }

    [HttpGet]
    public async Task<IActionResult> Details(int id, CancellationToken ct)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId))
        {
            return Forbid();
        }

        var unrestricted = User.IsInRole(RoleNames.Admin) || User.IsInRole(RoleNames.Advisor);
        var detail = await service.GetDetailsAsync(id, unrestricted ? null : userId, ct);
        return detail is null ? NotFound() : View(detail);
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = "Admin,Advisor")]
    public async Task<IActionResult> AssignTechnician(int id, AssignTechnicianViewModel input, CancellationToken ct)
    {
        if (!ModelState.IsValid)
        {
            TempData["ErrorMessage"] = "Teknisyen seçin.";
            return RedirectToAction(nameof(Details), new { id });
        }

        var result = await service.AssignTechnicianAsync(id, input.TechnicianId, ct);
        if (result.IsNotFound)
        {
            return NotFound();
        }

        if (result.Succeeded)
        {
            TempData["SuccessMessage"] = "Teknisyen ataması kaydedildi.";
        }
        else
        {
            TempData["ErrorMessage"] = result.ErrorMessage;
        }

        return RedirectToAction(nameof(Details), new { id });
    }
}
