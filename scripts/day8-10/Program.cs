using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using TechnicalService.Data;
using TechnicalService.Models.Entities;
using TechnicalService.Models.Enums;
using TechnicalService.Services.ServiceOrders;
using TechnicalService.ViewModels.ServiceOrders;

var configuration = new ConfigurationBuilder().AddUserSecrets<ApplicationDbContext>().AddEnvironmentVariables().Build();
var connection = configuration.GetConnectionString("DefaultConnection")!;
ApplicationDbContext Open() => new(new DbContextOptionsBuilder<ApplicationDbContext>().UseNpgsql(connection).Options);
ClaimsPrincipal Principal(string id, string role) => new(new ClaimsIdentity([new(ClaimTypes.NameIdentifier, id), new(ClaimTypes.Role, role)], "test"));
void Check(bool condition, string name) { if (!condition) throw new Exception(name); Console.WriteLine("PASS: " + name); }
await using var db = Open();
var adminId = await (from u in db.Users join ur in db.UserRoles on u.Id equals ur.UserId join r in db.Roles on ur.RoleId equals r.Id where r.Name == "Admin" select u.Id).FirstAsync();
var technicianId = await (from u in db.Users join ur in db.UserRoles on u.Id equals ur.UserId join r in db.Roles on ur.RoleId equals r.Id where r.Name == "Technician" && u.IsActive select u.Id).FirstAsync();
var admin = Principal(adminId, "Admin");
var tech = Principal(technicianId, "Technician");
var stranger = Principal("unassigned-user", "Technician");
var deviceId = await db.Devices.Where(d => d.IsActive && d.Customer.IsActive).Select(d => d.Id).FirstAsync();
var marker = "day810-" + Guid.NewGuid();
var type = new OperationType { Name = marker, DefaultLaborPrice = 123.45m };
db.OperationTypes.Add(type);
await db.SaveChangesAsync();
var service = new ServiceOrderService(db);
try
{
    await service.CreateAsync(new() { DeviceId = deviceId, Complaint = marker }, adminId);
    var id = await db.ServiceOrders.Where(s => s.Complaint == marker).Select(s => s.Id).SingleAsync();
    Check(await service.DetailAsync(id, stranger) is null, "Doğrudan detay erişimi kısıtlı");
    Check((await service.DiagnoseAsync(id, new() { Diagnosis = "izinsiz" }, stranger)).IsNotFound, "Doğrudan yazma erişimi kısıtlı");
    Check(!(await service.ChangeStatusAsync(id, new() { Status = ServiceStatus.Inspecting }, admin)).Succeeded, "Atamasız inceleme reddi");
    Check(!(await service.AssignAsync(id, new() { TechnicianId = adminId }, admin)).Succeeded, "Teknisyen olmayan kullanıcıya atama reddi");
    Check((await service.AssignAsync(id, new() { TechnicianId = technicianId }, admin)).Succeeded, "Teknisyen atama");
    Check(await service.DetailAsync(id, tech) is not null, "Atanmış teknisyen detayı");
    Check(!(await service.AssignAsync(id, new() { TechnicianId = technicianId }, tech)).Succeeded, "Teknisyen atama yapamaz");
    Check((await service.ChangeStatusAsync(id, new() { Status = ServiceStatus.Inspecting }, tech)).Succeeded, "İnceleme geçişi");
    Check(!(await service.ChangeStatusAsync(id, new() { Status = ServiceStatus.Inspecting }, tech)).Succeeded, "Tekrarlanan geçiş reddi");
    Check((await service.DiagnoseAsync(id, new() { Diagnosis = " Pil arızası " }, tech)).Succeeded, "Arıza tespiti");
    Check(!(await service.AddOperationAsync(id, new() { OperationTypeId = type.Id, Description = "iş", AppliedLaborPrice = -1 }, tech)).Succeeded, "Negatif ücret reddi");
    Check((await service.AddOperationAsync(id, new() { OperationTypeId = type.Id, Description = "Pil kontrolü" }, tech)).Succeeded, "Varsayılan fiyatla işçilik");
    type.DefaultLaborPrice = 999;
    await db.SaveChangesAsync();
    var detail = await service.DetailAsync(id, tech);
    Check(detail!.LaborTotal == 123.45m && detail.Total == 123.45m, "Geçmiş fiyat ve toplam korunur");
    Check(detail.History.Count == 2 && detail.History.Last().PreviousStatus == ServiceStatus.Accepted, "Durum geçmişi atomik");
    Check(!(await service.ChangeStatusAsync(id, new() { Status = ServiceStatus.Cancelled, Note = "iptal" }, admin)).Succeeded, "İşçilikli iptal reddi");
    Check(!(await service.ChangeStatusAsync(id, new() { Status = ServiceStatus.Completed }, tech)).Succeeded, "Genel rotadan tamamlama reddi");
    Check((await service.ChangeStatusAsync(id, new() { Status = ServiceStatus.Repairing }, tech)).Succeeded, "Tamir geçişi");
    await service.CreateAsync(new() { DeviceId = deviceId, Complaint = marker + "-cancel" }, adminId);
    var cancelId = await db.ServiceOrders.Where(s => s.Complaint == marker + "-cancel").Select(s => s.Id).SingleAsync();
    Check(!(await service.ChangeStatusAsync(cancelId, new() { Status = ServiceStatus.Cancelled }, admin)).Succeeded, "Gerekçesiz iptal reddi");
    Check((await service.ChangeStatusAsync(cancelId, new() { Status = ServiceStatus.Cancelled, Note = "Müşteri talebi" }, admin)).Succeeded, "Boş serviste iptal");
    Check(!(await service.AddOperationAsync(cancelId, new() { OperationTypeId = type.Id, Description = "iş" }, admin)).Succeeded, "Kapalı servise işçilik reddi");
    Check(!(await service.ChangeStatusAsync(cancelId, new() { Status = ServiceStatus.Cancelled, Note = "tekrar" }, admin)).Succeeded, "Tekrar iptal reddi");
    var cancelled = await db.ServiceOrders.AsNoTracking().SingleAsync(s => s.Id == cancelId);
    Check(cancelled.CancelledAt != null && cancelled.CancellationReason == "Müşteri talebi", "İptal tarihi ve gerekçesi");
}
finally
{
    var query = db.ServiceOrders.Where(s => s.Complaint.StartsWith(marker));
    await db.ServiceStatusHistories.Where(h => query.Select(s => s.Id).Contains(h.ServiceOrderId)).ExecuteDeleteAsync();
    await db.ServiceOperations.Where(o => query.Select(s => s.Id).Contains(o.ServiceOrderId)).ExecuteDeleteAsync();
    await query.ExecuteDeleteAsync();
    await db.OperationTypes.Where(o => o.Id == type.Id).ExecuteDeleteAsync();
}
