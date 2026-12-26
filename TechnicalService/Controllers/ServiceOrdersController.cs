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
        var model = await service.DetailAsync(id, User, ct);
        return model is null ? NotFound() : View(model);
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = "Admin,Advisor")]
    public Task<IActionResult> Assign(int id, [Bind(Prefix = "Assignment")] AssignTechnicianInput input, CancellationToken ct) =>
        HandleAsync(id, input, "Assignment", "Teknisyen ataması kaydedildi.", () => service.AssignAsync(id, input, User, ct), ct);

    [HttpPost, ValidateAntiForgeryToken]
    public Task<IActionResult> Diagnose(int id, [Bind(Prefix = "DiagnosisForm")] DiagnosisInput input, CancellationToken ct) =>
        HandleAsync(id, input, "DiagnosisForm", "Arıza tespiti kaydedildi.", () => service.DiagnoseAsync(id, input, User, ct), ct);

    [HttpPost, ValidateAntiForgeryToken]
    public Task<IActionResult> AddOperation(int id, [Bind(Prefix = "Operation")] AddOperationInput input, CancellationToken ct) =>
        HandleAsync(id, input, "Operation", "İşçilik kaydedildi.", () => service.AddOperationAsync(id, input, User, ct), ct);

    [HttpPost, ValidateAntiForgeryToken]
    public Task<IActionResult> ChangeStatus(int id, [Bind(Prefix = "Transition")] ChangeStatusInput input, CancellationToken ct) =>
        HandleAsync(id, input, "Transition", "Servis durumu güncellendi.", () => service.ChangeStatusAsync(id, input, User, ct), ct);

    private async Task<IActionResult> HandleAsync(int id, object input, string prefix, string successMessage,
        Func<Task<TechnicalService.Services.Common.ServiceResult>> action, CancellationToken ct)
    {
        // Check record access even for invalid input, before returning any detail metadata.
        var model = await service.DetailAsync(id, User, ct);
        if (model is null) return NotFound();
        if (ModelState.IsValid)
        {
            var result = await action();
            if (result.IsNotFound) return NotFound();
            if (result.Succeeded)
            {
                TempData["SuccessMessage"] = successMessage;
                return RedirectToAction(nameof(Details), new { id });
            }
            // Refresh the detail after a failed mutation to reflect concurrent status or stock changes.
            model = await service.DetailAsync(id, User, ct);
            if (model is null) return NotFound();
            ModelState.AddModelError(result.FieldName is null ? "" : (prefix.Length == 0 ? "" : prefix + ".") + result.FieldName, result.ErrorMessage!);
        }
        if (input is AssignTechnicianInput assignment) model.Assignment = assignment;
        if (input is DiagnosisInput diagnosis) model.DiagnosisForm = diagnosis;
        if (input is AddOperationInput operation) model.Operation = operation;
        if (input is UsePartInput part) model.Part = part;
        if (input is ChangeStatusInput transition) model.Transition = transition;
        return View("Details", model);
    }
    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = "Admin,Advisor")]
    public Task<IActionResult> AssignTechnician(int id, AssignTechnicianInput input, CancellationToken ct) =>
        HandleAsync(id, input, "", "Teknisyen ataması kaydedildi.", () => service.AssignAsync(id, input, User, ct), ct);

    [HttpPost, ValidateAntiForgeryToken]
    public Task<IActionResult> UsePart(int id, [Bind(Prefix = "Part")] UsePartInput input, CancellationToken ct) =>
        HandleAsync(id, input, "Part", "Parça kullanımı kaydedildi.", () => service.UsePartAsync(id, input, User, ct), ct);
    [HttpPost, ValidateAntiForgeryToken]
    public Task<IActionResult> Complete(int id, CancellationToken ct) =>
        HandleAsync(id, new object(), "", "Servis tamamlandı.", () => service.CompleteAsync(id, User, ct), ct);
    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = "Admin,Advisor")]
    public Task<IActionResult> Deliver(int id, CancellationToken ct) =>
        HandleAsync(id, new object(), "", "Cihaz teslim edildi.", () => service.DeliverAsync(id, User, ct), ct);
}
