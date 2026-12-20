using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TechnicalService.Services.Reports;
using TechnicalService.ViewModels.Reports;
namespace TechnicalService.Controllers;

[Authorize(Roles = "Admin,Advisor")]
public sealed class ReportsController(ReportService service) : Controller
{
    [HttpGet] public Task<IActionResult> OpenServices(ReportFilter filter,CancellationToken ct) => Render(filter,()=>service.OpenAsync(filter,ct));
    [HttpGet] public Task<IActionResult> TechnicianWorkload(ReportFilter filter,CancellationToken ct) => Render(filter,()=>service.WorkloadAsync(filter,ct));
    [HttpGet, Authorize(Roles = "Admin")] public Task<IActionResult> LowStock(ReportFilter filter,CancellationToken ct) => Render(filter,()=>service.LowStockAsync(filter,ct));
    [HttpGet] public Task<IActionResult> CustomerHistory(ReportFilter filter,CancellationToken ct) => Render(filter,()=>service.HistoryAsync(filter,ct));
    [HttpGet] public Task<IActionResult> MonthlyTotals(ReportFilter filter,CancellationToken ct) => Render(filter,()=>service.MonthlyAsync(filter,ct));
    [HttpGet] public Task<IActionResult> MaskedCustomers(ReportFilter filter,CancellationToken ct) => Render(filter,()=>service.MaskedAsync(filter,ct));
    private async Task<IActionResult> Render<T>(ReportFilter filter,Func<Task<ReportPage<T>>> query)
    {
        if(!ModelState.IsValid) return View(new ReportPage<T>([],filter,0));
        return View(await query());
    }
}
