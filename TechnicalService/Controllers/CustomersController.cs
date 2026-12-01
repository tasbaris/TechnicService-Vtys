using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TechnicalService.Constants;
using TechnicalService.Services.Customers;
using TechnicalService.ViewModels.Customers;

namespace TechnicalService.Controllers;

[Authorize(Roles = $"{RoleNames.Admin},{RoleNames.Advisor}")]
public sealed class CustomersController : Controller
{
    private readonly ICustomerService _customerService;

    public CustomersController(ICustomerService customerService)
    {
        _customerService = customerService;
    }

    [HttpGet]
    public async Task<IActionResult> Index(
        string? q = null,
        bool? isActive = null,
        int page = 1,
        int pageSize = 10,
        CancellationToken ct = default)
    {
        var model = await _customerService.GetCustomersAsync(q, isActive, page, pageSize, ct);
        return View(model);
    }

    [HttpGet]
    public async Task<IActionResult> Details(int id, CancellationToken ct = default)
    {
        var model = await _customerService.GetCustomerDetailAsync(id, ct);
        if (model is null)
        {
            return NotFound();
        }

        return View(model);
    }

    [HttpGet]
    public IActionResult Create()
    {
        return View(new CreateCustomerViewModel());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(CreateCustomerViewModel model, CancellationToken ct = default)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var result = await _customerService.CreateCustomerAsync(model, ct);
        if (!result.Succeeded)
        {
            ModelState.AddModelError(
                result.FieldName ?? string.Empty,
                result.ErrorMessage ?? "Müşteri oluşturulamadı.");
            return View(model);
        }

        TempData["SuccessMessage"] = "Müşteri başarıyla oluşturuldu.";
        return RedirectToAction(nameof(Details), new { id = result.Value });
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id, CancellationToken ct = default)
    {
        var model = await _customerService.GetCustomerForEditAsync(id, ct);
        if (model is null)
        {
            return NotFound();
        }

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit([FromRoute] int id, EditCustomerViewModel model, CancellationToken ct = default)
    {
        if (id != model.Id)
        {
            return BadRequest();
        }

        if (!ModelState.IsValid)
        {
            var existing = await _customerService.GetCustomerForEditAsync(id, ct);
            if (existing is null)
            {
                return NotFound();
            }

            model.IsActive = existing.IsActive;
            return View(model);
        }

        var result = await _customerService.UpdateCustomerAsync(id, model, ct);
        if (result.IsNotFound)
        {
            return NotFound();
        }

        if (!result.Succeeded)
        {
            var existing = await _customerService.GetCustomerForEditAsync(id, ct);
            if (existing is null)
            {
                return NotFound();
            }

            model.IsActive = existing.IsActive;
            ModelState.AddModelError(
                result.FieldName ?? string.Empty,
                result.ErrorMessage ?? "Müşteri bilgileri güncellenemedi.");
            return View(model);
        }

        TempData["SuccessMessage"] = "Müşteri bilgileri başarıyla güncellendi.";
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Deactivate(int id, string? returnUrl = null, CancellationToken ct = default)
    {
        var result = await _customerService.SetCustomerActiveStatusAsync(id, false, ct);
        if (result.IsNotFound)
        {
            return NotFound();
        }

        if (result.Succeeded)
        {
            TempData["SuccessMessage"] = "Müşteri pasifleştirildi.";
        }
        else
        {
            TempData["ErrorMessage"] = result.ErrorMessage ?? "Müşteri pasifleştirilemedi.";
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
        var result = await _customerService.SetCustomerActiveStatusAsync(id, true, ct);
        if (result.IsNotFound)
        {
            return NotFound();
        }

        if (result.Succeeded)
        {
            TempData["SuccessMessage"] = "Müşteri aktifleştirildi.";
        }
        else
        {
            TempData["ErrorMessage"] = result.ErrorMessage ?? "Müşteri aktifleştirilemedi.";
        }

        if (!string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl))
        {
            return LocalRedirect(returnUrl);
        }

        return RedirectToAction(nameof(Details), new { id });
    }
}
