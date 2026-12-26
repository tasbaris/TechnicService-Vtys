using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TechnicalService.Constants;
using TechnicalService.Services.SpareParts;
using TechnicalService.ViewModels.SpareParts;

namespace TechnicalService.Controllers;

[Authorize(Roles = RoleNames.Admin)]
public sealed class SparePartsController(SparePartService service) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(string? q = null, bool? isActive = null, int page = 1, int pageSize = 10,
        CancellationToken ct = default)
    {
        if (!ModelState.IsValid)
            return View(new SparePartPage([], q, isActive, 1, 10, 0, 0, 0));

        return View(await service.ListAsync(q, isActive, page, pageSize, ct));
    }

    [HttpGet]
    public async Task<IActionResult> Details(int id, CancellationToken ct)
    {
        var model = await service.DetailAsync(id, ct);
        return model is null ? NotFound() : View(model);
    }

    [HttpGet]
    public IActionResult Create() => View("Form", new SparePartInput());

    [HttpGet]
    public async Task<IActionResult> Edit(int id, CancellationToken ct)
    {
        var model = await service.GetForEditAsync(id, ct);
        if (model is null) return NotFound();
        ViewData["PartId"] = id;
        return View("Form", model);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public Task<IActionResult> Create(SparePartInput input, CancellationToken ct) => SaveAsync(null, input, ct);

    [HttpPost, ValidateAntiForgeryToken]
    public Task<IActionResult> Edit(int id, SparePartInput input, CancellationToken ct) => SaveAsync(id, input, ct);

    private async Task<IActionResult> SaveAsync(int? id, SparePartInput input, CancellationToken ct)
    {
        ViewData["PartId"] = id;
        if (!ModelState.IsValid) return View("Form", input);

        var result = await service.SaveAsync(id, input, ct);
        if (result.IsNotFound) return NotFound();
        if (!result.Succeeded)
        {
            ModelState.AddModelError(result.FieldName ?? "", result.ErrorMessage!);
            return View("Form", input);
        }

        TempData["SuccessMessage"] = id.HasValue ? "Parça bilgileri güncellendi." : "Parça kaydı oluşturuldu.";
        return RedirectToAction(nameof(Details), new { id = result.Value });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> StockIn(int id, [Bind(Prefix = "Entry")] StockEntryInput input, CancellationToken ct)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId)) return Forbid();

        if (ModelState.IsValid)
        {
            var result = await service.AddStockAsync(id, input, userId, ct);
            if (result.IsNotFound) return NotFound();
            if (result.Succeeded)
            {
                TempData["SuccessMessage"] = "Stok girişi kaydedildi.";
                return RedirectToAction(nameof(Details), new { id });
            }

            ModelState.AddModelError(result.FieldName is null ? "" : "Entry." + result.FieldName, result.ErrorMessage!);
        }

        var model = await service.DetailAsync(id, ct);
        if (model is null) return NotFound();
        model.Entry = input;
        return View("Details", model);
    }
}
