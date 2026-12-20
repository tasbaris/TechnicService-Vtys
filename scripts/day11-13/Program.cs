using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using TechnicalService.Data;
using TechnicalService.Models.Entities;
using TechnicalService.Models.Enums;
using TechnicalService.Services.ServiceOrders;
using TechnicalService.Services.SpareParts;

var config = new ConfigurationBuilder().AddUserSecrets<ApplicationDbContext>().AddEnvironmentVariables().Build();
var connection = config.GetConnectionString("DefaultConnection")!;
ApplicationDbContext Open() => new(new DbContextOptionsBuilder<ApplicationDbContext>().UseNpgsql(connection).Options);
void Check(bool condition, string name) { if (!condition) throw new Exception(name); Console.WriteLine("PASS: " + name); }
await using var db = Open();
await db.Database.MigrateAsync();
var adminId = await (from u in db.Users join ur in db.UserRoles on u.Id equals ur.UserId join r in db.Roles on ur.RoleId equals r.Id where r.Name == "Admin" select u.Id).FirstAsync();
var techId = await (from u in db.Users join ur in db.UserRoles on u.Id equals ur.UserId join r in db.Roles on ur.RoleId equals r.Id where r.Name == "Technician" && u.IsActive select u.Id).FirstAsync();
ClaimsPrincipal User(string id, string role) => new(new ClaimsIdentity([new(ClaimTypes.NameIdentifier,id),new(ClaimTypes.Role,role)],"test"));
var admin = User(adminId,"Admin"); var tech = User(techId,"Technician");
var marker = "day1113-" + Guid.NewGuid();
var deviceId = await db.Devices.Where(d => d.IsActive && d.Customer.IsActive).Select(d => d.Id).FirstAsync();
var part = new SparePart { PartCode = marker, Name = marker, UnitPrice = 42.50m };
db.SpareParts.Add(part); await db.SaveChangesAsync();
async Task<int> Order()
{
    await using var context = Open();
    var s = new ServiceOrderService(context);
    var result = await s.CreateAsync(new() { DeviceId = deviceId, Complaint = marker }, adminId);
    var id = await context.ServiceOrders.Where(o => o.ServiceNumber == result.Value).Select(o => o.Id).SingleAsync();
    await s.AssignAsync(id,new() { TechnicianId = techId },admin);
    await s.ChangeStatusAsync(id,new() { Status = ServiceStatus.Inspecting },tech);
    await s.DiagnoseAsync(id,new() { Diagnosis = "Arıza" },tech);
    return id;
}
try
{
    var stock = new SparePartService(db);
    Check(!(await stock.AddStockAsync(part.Id,new() { Quantity = -1 },adminId,default)).Succeeded,"Negatif stok reddi");
    Check((await stock.AddStockAsync(part.Id,new() { Quantity = 1 },adminId,default)).Succeeded,"Stok girişi");
    var a = await Order(); var b = await Order();
    var s = new ServiceOrderService(db);
    Check(!(await s.CompleteAsync(a,tech)).Succeeded,"İşlemsiz tamamlama reddi");
    Check(!(await s.UsePartAsync(a,new() { SparePartId = part.Id, Quantity = 0 },tech)).Succeeded,"Sıfır kullanım reddi");
    var attempts = await Task.WhenAll(new[] {a,b}.Select(async id => {
        await using var context = Open();
        return await new ServiceOrderService(context).UsePartAsync(id,new() { SparePartId = part.Id, Quantity = 1 },tech);
    }));
    Check(attempts.Count(r => r.Succeeded)==1,"Son parçada yalnızca tek eşzamanlı kullanım");
    var winner = attempts[0].Succeeded ? a : b;
    Check(await db.PartUsages.CountAsync(p => p.SparePartId==part.Id)==1 && await db.SpareParts.Where(p=>p.Id==part.Id).Select(p=>p.StockQuantity).SingleAsync()==0,"Stok ve kullanım tutarlılığı");
    Check(await db.StockMovements.CountAsync(m=>m.SparePartId==part.Id)==2,"Başarısız kullanım yarım hareket bırakmaz");
    // Force a failure after writes by wrapping the procedure call and rolling back its transaction.
    await using (var context = Open())
    {
        await new SparePartService(context).AddStockAsync(part.Id,new() { Quantity=1 },adminId,default);
        await using var tx = await context.Database.BeginTransactionAsync();
        await context.Database.ExecuteSqlInterpolatedAsync($"CALL sp_use_spare_part({winner},{part.Id},{1},{techId})");
        await tx.RollbackAsync();
    }
    Check(await db.PartUsages.CountAsync(p=>p.SparePartId==part.Id)==1,"Rollback kullanım kaydını geri alır");
    Check(await db.SpareParts.Where(p=>p.Id==part.Id).Select(p=>p.StockQuantity).SingleAsync()==1,"Rollback stok düşümünü geri alır");
    await db.SpareParts.Where(p=>p.Id==part.Id).ExecuteUpdateAsync(p=>p.SetProperty(x=>x.UnitPrice,99m));
    var detail = await s.DetailAsync(winner,tech);
    Check(detail!.Total==42.50m && detail.DurationHours is null,"SQL toplamı geçmiş fiyattan; açık servis süresi boş");
    Check((await s.CompleteAsync(winner,tech)).Succeeded,"Prosedürle tamamlama");
    Check(!(await s.CompleteAsync(winner,tech)).Succeeded,"Tekrar tamamlama reddi");
    Check(!(await s.UsePartAsync(winner,new() { SparePartId=part.Id, Quantity=1 },tech)).Succeeded,"Tamamlanana parça reddi");
    Check(!(await s.AddOperationAsync(winner,new() { Description="iş", OperationTypeId=1 },tech)).Succeeded,"Tamamlanana işçilik reddi");
    detail = await s.DetailAsync(winner,tech);
    Check(detail!.DurationHours >= 0 && detail.History.Count(h=>h.NewStatus==ServiceStatus.Completed)==1,"Süre fonksiyonu ve tek tamamlama geçmişi");
    Check(!(await s.DeliverAsync(winner,tech)).Succeeded,"Teknisyen teslim yapamaz");
    Check((await s.DeliverAsync(winner,admin)).Succeeded,"Danışman/yönetici teslim");
    Check(!(await s.DeliverAsync(winner,admin)).Succeeded,"Tekrar teslim reddi");
    Check((await s.UsePartAsync(b,new() { SparePartId=part.Id, Quantity=1 },User("foreign","Technician"))).IsNotFound,"Yabancı teknisyen prosedür erişimi reddi");
    // Race part usage against completion on a fresh service with existing labor/part.
    var race = await Order();
    await stock.AddStockAsync(part.Id,new() { Quantity=2 },adminId,default);
    await s.UsePartAsync(race,new() { SparePartId=part.Id, Quantity=1 },tech);
    var racing = await Task.WhenAll(Enumerable.Range(0,2).Select(async n => {
        await using var context=Open(); var service=new ServiceOrderService(context);
        return n==0 ? await service.CompleteAsync(race,tech) : await service.UsePartAsync(race,new() { SparePartId=part.Id,Quantity=1 },tech);
    }));
    var completed=await db.ServiceOrders.AsNoTracking().SingleAsync(o=>o.Id==race);
    Check(racing[0].Succeeded && !await db.PartUsages.AnyAsync(p=>p.ServiceOrderId==race && p.UsedAt>completed.CompletedAt),"Tamamlama/parça yarışı tutarlı");
    var quantity=await db.SpareParts.Where(p=>p.Id==part.Id).Select(p=>p.StockQuantity).SingleAsync();
    var movementSum=await db.StockMovements.Where(m=>m.SparePartId==part.Id).SumAsync(m=>m.QuantityChange);
    Check(quantity==movementSum,"Stok hareket mutabakatı");
}
finally
{
    var ids=db.ServiceOrders.Where(o=>o.Complaint==marker).Select(o=>o.Id);
    await db.StockMovements.Where(m=>m.SparePartId==part.Id).ExecuteDeleteAsync();
    await db.PartUsages.Where(p=>p.SparePartId==part.Id).ExecuteDeleteAsync();
    await db.ServiceStatusHistories.Where(h=>ids.Contains(h.ServiceOrderId)).ExecuteDeleteAsync();
    await db.ServiceOrders.Where(o=>o.Complaint==marker).ExecuteDeleteAsync();
    await db.SpareParts.Where(p=>p.Id==part.Id).ExecuteDeleteAsync();
}
