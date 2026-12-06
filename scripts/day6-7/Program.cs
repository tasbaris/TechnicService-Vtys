using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using TechnicalService.Data;
using TechnicalService.Services.ServiceOrders;
using TechnicalService.ViewModels.ServiceOrders;
using TechnicalService.Models.Enums;

var config = new ConfigurationBuilder().AddUserSecrets<ApplicationDbContext>().AddEnvironmentVariables().Build();
var connection = config.GetConnectionString("DefaultConnection") ?? throw new Exception("DB bağlantısı eksik.");
ApplicationDbContext Open() => new(new DbContextOptionsBuilder<ApplicationDbContext>().UseNpgsql(connection).Options);
void Check(bool ok, string name) { if (!ok) throw new Exception(name); Console.WriteLine("PASS: " + name); }
await using var db = Open();
var device = await db.Devices.FirstAsync(d => d.IsActive && d.Customer.IsActive);
var user = await db.Users.FirstAsync(u => u.IsActive);
var marker = "verify-day67-" + Guid.NewGuid();
try
{
    var numbers = await Task.WhenAll(Enumerable.Range(0, 8).Select(async _ => {
        await using var context = Open();
        var result = await new ServiceOrderService(context).CreateAsync(new() { DeviceId = device.Id, Complaint = marker }, user.Id);
        Check(result.Succeeded, "Servis açılışı");
        return result.Value;
    }));
    Check(numbers.Distinct().Count() == 8, "Eşzamanlı benzersiz servis numarası");
    var records = await db.ServiceOrders.Where(s => s.Complaint == marker).Include(s => s.StatusHistories).ToListAsync();
    Check(records.All(s => s.Status == ServiceStatus.Accepted && s.StatusHistories.Count == 1 && s.StatusHistories.Single().PreviousStatus == null && s.StatusHistories.Single().ChangedByUserId == user.Id), "İlk durum geçmişi");
    var service = new ServiceOrderService(db);
    Check(!(await service.CreateAsync(new() { DeviceId = -1, Complaint = "test" }, user.Id)).Succeeded, "Olmayan cihaz reddi");
    Check(!(await service.CreateAsync(new() { DeviceId = device.Id, Complaint = " " }, user.Id)).Succeeded, "Boş şikâyet reddi");
    records[0].TechnicianId = user.Id;
    await db.SaveChangesAsync();
    var own = await service.ListAsync(new() { ServiceNumber = records[0].ServiceNumber }, user.Id);
    Check(own.TotalCount == 1, "Atanmış kayıt görünür");
    var hidden = await service.ListAsync(new() { ServiceNumber = records[1].ServiceNumber }, user.Id);
    Check(hidden.TotalCount == 0, "Atanmamış kayıt görünmez");
    var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, TimeZoneInfo.FindSystemTimeZoneById("Europe/Istanbul")));
    var filtered = await service.ListAsync(new() { ServiceNumber = records[0].ServiceNumber, Status = ServiceStatus.Accepted, From = today, To = today, Page = int.MaxValue, PageSize = 1 }, null);
    Check(filtered.TotalCount == 1 && filtered.Filter.Page == 1, "Birleşik filtreler ve sayfalama");
    Check((await service.ListAsync(new() { ServiceNumber = "%" }, null)).TotalCount == 0, "LIKE joker kaçırma");
}
finally
{
    await db.ServiceStatusHistories.Where(h => h.ServiceOrder.Complaint == marker).ExecuteDeleteAsync();
    await db.ServiceOrders.Where(s => s.Complaint == marker).ExecuteDeleteAsync();
}
