using System.Diagnostics;
using System.Net;
using System.Security.Claims;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Npgsql;
using TechnicalService.Data;
using TechnicalService.Models.Entities;
using TechnicalService.Models.Enums;
using TechnicalService.Services.Reports;
using TechnicalService.Services.ServiceOrders;
using TechnicalService.Services.SpareParts;
using TechnicalService.ViewModels.Reports;

var config=new ConfigurationBuilder().AddUserSecrets<ApplicationDbContext>().AddEnvironmentVariables().Build();
var owner=config.GetConnectionString("DefaultConnection")!;
var ownerBuilder=new NpgsqlConnectionStringBuilder(owner);
var adminBuilder=new NpgsqlConnectionStringBuilder { Host="/tmp", Database=ownerBuilder.Database, Username=Environment.UserName };
await using var admin=new NpgsqlConnection(adminBuilder.ConnectionString); await admin.OpenAsync();
void Check(bool valid,string name) { if(!valid) throw new Exception(name); Console.WriteLine("PASS: "+name); }
async Task Sql(NpgsqlConnection connection,string sql) { await using var cmd=new NpgsqlCommand(sql,connection); await cmd.ExecuteNonQueryAsync(); }
async Task Denied(NpgsqlConnection connection,string sql,string name)
{
    try { await Sql(connection,sql); throw new Exception("Beklenen yetki reddi yok: "+name); }
    catch(PostgresException ex) when(ex.SqlState=="42501") { Check(true,name); }
}
if(args.Contains("--fresh"))
{
    var database="technical_service_verify_"+Guid.NewGuid().ToString("N");
    var quote=new NpgsqlCommandBuilder();
    await Sql(admin,$"CREATE DATABASE {quote.QuoteIdentifier(database)} OWNER {quote.QuoteIdentifier(ownerBuilder.Username!)}");
    try
    {
        var fresh=new NpgsqlConnectionStringBuilder(owner){Database=database,Pooling=false};
        await using var empty=new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseNpgsql(fresh.ConnectionString).Options);
        await empty.Database.MigrateAsync();
        await using var emptyReports=new ReportingDbContext(new DbContextOptionsBuilder<ReportingDbContext>().UseNpgsql(fresh.ConnectionString).Options);
        var reports=new ReportService(emptyReports);
        Check((await empty.Database.GetAppliedMigrationsAsync()).Count()==empty.Database.GetMigrations().Count(),"Boş DB üzerinde tüm migration kurulumu");
        Check((await reports.OpenAsync(new(),default)).TotalCount==0 && (await reports.WorkloadAsync(new(),default)).TotalCount==0 &&
            (await reports.LowStockAsync(new(),default)).TotalCount==0 && (await reports.HistoryAsync(new(),default)).TotalCount==0 &&
            (await reports.MonthlyAsync(new(),default)).TotalCount==0 && (await reports.MaskedAsync(new(),default)).TotalCount==0,"Boş DB üzerinde altı view ve rapor çalışır");
    }
    finally {await Sql(admin,$"DROP DATABASE {quote.QuoteIdentifier(database)} WITH (FORCE)");}
    return;
}
var runtimePassword=config.GetConnectionString("RuntimeConnection") is { } existingRuntime ? new NpgsqlConnectionStringBuilder(existingRuntime).Password! : Convert.ToHexString(System.Security.Cryptography.RandomNumberGenerator.GetBytes(32));
var reportPassword=config.GetConnectionString("ReportingConnection") is { } existingReport ? new NpgsqlConnectionStringBuilder(existingReport).Password! : Convert.ToHexString(System.Security.Cryptography.RandomNumberGenerator.GetBytes(32));
// Dedicated logins; secrets never enter shell commands or repository files.
foreach(var (role,password,group) in new[] {("technical_service_runtime",runtimePassword,"technical_service_app"),("technical_service_reporting",reportPassword,"technical_service_report")})
{
    await using var exists=new NpgsqlCommand("SELECT EXISTS(SELECT 1 FROM pg_roles WHERE rolname=@name)",admin); exists.Parameters.AddWithValue("name",role);
    if(!(bool)(await exists.ExecuteScalarAsync())!) await Sql(admin,$"CREATE ROLE {role} LOGIN NOSUPERUSER NOCREATEDB NOCREATEROLE INHERIT");
    await Sql(admin,$"ALTER ROLE {role} PASSWORD '{password.Replace("'", "''")}'");
    await Sql(admin,$"GRANT {group} TO {role}");
}
string Login(string name,string password) { var b=new NpgsqlConnectionStringBuilder(owner) { Username=name, Password=password, Pooling=false }; return b.ConnectionString; }
var runtime=Login("technical_service_runtime",runtimePassword); var reporting=Login("technical_service_reporting",reportPassword);
await using var appConnection=new NpgsqlConnection(runtime); await appConnection.OpenAsync();
await using var reportConnection=new NpgsqlConnection(reporting); await reportConnection.OpenAsync();
await Denied(reportConnection,"SELECT * FROM \"Customers\"","Rapor rolü ham müşteriyi okuyamaz");
await Denied(reportConnection,"SELECT * FROM \"AspNetUsers\"","Rapor rolü kullanıcı tablosunu okuyamaz");
await Denied(reportConnection,"INSERT INTO \"Customers\" (\"FirstName\",\"LastName\",\"Phone\",\"IsActive\",\"CreatedAt\") VALUES ('a','b','x',true,now())","Rapor rolü yazamaz");
await Denied(reportConnection,"CREATE TABLE public.permission_probe (id int)","Rapor rolü şema değiştiremez");
await Denied(appConnection,"CREATE TABLE public.permission_probe (id int)","Uygulama rolü şema değiştiremez");
await Denied(appConnection,"UPDATE \"__EFMigrationsHistory\" SET \"ProductVersion\"='test'","Uygulama rolü migration geçmişini değiştiremez");
await using(var cmd=new NpgsqlCommand("SELECT pg_get_userbyid(datdba)<>current_user AND NOT (SELECT rolsuper OR rolcreatedb OR rolcreaterole FROM pg_roles WHERE rolname=current_user) FROM pg_database WHERE datname=current_database()",appConnection))
    Check((bool)(await cmd.ExecuteScalarAsync())!,"Uygulama bağlantısı DB sahibi/yönetici değil");
await using var db=new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseNpgsql(owner).Options);
var adminId=await (from u in db.Users join ur in db.UserRoles on u.Id equals ur.UserId join r in db.Roles on ur.RoleId equals r.Id where r.Name=="Admin" select u.Id).FirstAsync();
var techId=await (from u in db.Users join ur in db.UserRoles on u.Id equals ur.UserId join r in db.Roles on ur.RoleId equals r.Id where r.Name=="Technician" select u.Id).FirstAsync();
ClaimsPrincipal User(string id,string role)=>new(new ClaimsIdentity([new(ClaimTypes.NameIdentifier,id),new(ClaimTypes.Role,role)],"test"));
var marker="report-"+Guid.NewGuid();
var customer=new Customer {FirstName=marker,LastName="Test",Phone="05991112233",Email="report@example.com"};
var device=new Device {Customer=customer,DeviceType="Test",Brand="Test",Model="Test"};
var part=new SparePart {PartCode=marker,Name=marker,UnitPrice=15,CriticalStockThreshold=1};
db.Devices.Add(device); db.SpareParts.Add(part); await db.SaveChangesAsync();
var orderIds=new List<int>();
Process? server=null;
try
{
    // Deliberately separate opening and completion month; UTC midnight boundary maps to January in Istanbul.
    foreach(var (completed,price) in new[] {(new DateTime(2031,12,31,22,0,0,DateTimeKind.Utc),10m),(new DateTime(2032,1,15,9,0,0,DateTimeKind.Utc),20m)})
    {
        var order=new ServiceOrder {DeviceId=device.Id,CreatedByUserId=adminId,TechnicianId=techId,Complaint=marker,Diagnosis="test",Status=ServiceStatus.Completed,OpenedAt=new DateTime(2031,11,1,0,0,0,DateTimeKind.Utc),CompletedAt=completed};
        order.ServiceOperations.Add(new ServiceOperation {OperationTypeId=await db.OperationTypes.Select(o=>o.Id).FirstAsync(),Description="test",AppliedLaborPrice=price,PerformedByUserId=techId});
        db.ServiceOrders.Add(order); await db.SaveChangesAsync(); orderIds.Add(order.Id);
    }
    await using var appDb=new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseNpgsql(runtime).Options);
    var service=new ServiceOrderService(appDb); var actor=User(adminId,"Admin"); var technician=User(techId,"Technician");
    var creation=await service.CreateAsync(new(){DeviceId=device.Id,Complaint=marker},adminId);
    Check(creation.Succeeded,"Sınırlı uygulama rolüyle servis açılışı");
    var openId=await appDb.ServiceOrders.Where(o=>o.ServiceNumber==creation.Value).Select(o=>o.Id).SingleAsync(); orderIds.Add(openId);
    await service.AssignAsync(openId,new(){TechnicianId=techId},actor);
    await service.ChangeStatusAsync(openId,new(){Status=ServiceStatus.Inspecting},technician);
    await service.DiagnoseAsync(openId,new(){Diagnosis="Test"},technician);
    Check((await new SparePartService(appDb).AddStockAsync(part.Id,new(){Quantity=1},adminId,default)).Succeeded,"Sınırlı uygulama rolüyle stok girişi");
    Check((await service.UsePartAsync(openId,new(){SparePartId=part.Id,Quantity=1},technician)).Succeeded,"Sınırlı uygulama rolüyle parça prosedürü");
    await using var reportsDb=new ReportingDbContext(new DbContextOptionsBuilder<ReportingDbContext>().UseNpgsql(reporting).Options);
    var reports=new ReportService(reportsDb);
    Check((await reports.OpenAsync(new(){CustomerId=customer.Id},default)).TotalCount==1,"Açık servis view ve müşteri filtresi");
    Check((await reports.WorkloadAsync(new(){PageSize=100},default)).Items.Any(w=>w.TechnicianId==techId && w.OpenCount>=1),"Teknisyen iş yükü view");
    Check((await reports.LowStockAsync(new(){PageSize=100},default)).Items.Any(p=>p.SparePartId==part.Id),"Kritik stok view");
    var history=await reports.HistoryAsync(new(){CustomerId=customer.Id},default);
    Check(history.TotalCount==3 && history.Items.Sum(h=>h.Total)==45m,"Geçmiş view ve kaydedilmiş fiyat toplamı");
    var firstDay=new ReportFilter{CustomerId=customer.Id,From=new(2032,1,1),To=new(2032,1,1)};
    var monthly=await reports.MonthlyAsync(firstDay,default);
    Check(monthly.Items.Single().CompletedCount==1 && monthly.Items.Single().Total==10m && monthly.Items.Single().Month==new DateOnly(2032,1,1),"Aylık rapor İstanbul tarihi ve toplama öncesi gün filtresi");
    Check((await reports.MonthlyAsync(new(){CustomerId=customer.Id,From=new(2032,1,1),To=new(2032,1,31)},default)).Items.Single().Total==30m,"Aylık tamamlanma toplamı açılış tarihinden bağımsız");
    Check((await reports.MonthlyAsync(new(),default)).TotalCount>0,"Aylık özet view doğrudan sorgusu");
    Check((await reports.HistoryAsync(new(){CustomerId=customer.Id,From=new(2032,1,1),To=new(2032,1,1)},default)).TotalCount==1,"Geçmiş filtresi tamamlanma tarihine göre");
    var masked=(await reports.MaskedAsync(new(){CustomerId=customer.Id},default)).Items.Single();
    Check(masked.MaskedPhone=="*******2233" && masked.MaskedEmail=="r***@example.com","Maskeli view gerçek telefon/e-postayı gizler");
    Check((await reports.HistoryAsync(new(){CustomerId=customer.Id,Page=int.MaxValue,PageSize=1},default)).Filter.Page==3,"Rapor sayfalama sınırı");
    Check((await reports.MonthlyAsync(new(){From=new(2200,1,1),To=new(2200,1,2)},default)).TotalCount==0,"Boş veri raporu");
    try { await reportsDb.SaveChangesAsync(); Check(false,"Rapor DbContext salt okunur"); } catch(InvalidOperationException) { Check(true,"Rapor DbContext salt okunur"); }
    Check((await service.CompleteAsync(openId,technician)).Succeeded,"Sınırlı uygulama rolüyle tamamlama prosedürü");
    Check((await service.DeliverAsync(openId,actor)).Succeeded,"Sınırlı uygulama rolüyle teslim");
    // Start the real MVC app with restricted connections, including Identity startup.
    var start=new ProcessStartInfo("/usr/local/share/dotnet/dotnet") {WorkingDirectory=Path.GetFullPath("TechnicalService"),RedirectStandardOutput=true,RedirectStandardError=true};
    start.ArgumentList.Add("bin/Debug/net10.0/TechnicalService.dll");
    start.Environment["ASPNETCORE_ENVIRONMENT"]="Development"; start.Environment["ASPNETCORE_URLS"]="http://127.0.0.1:5096";
    start.Environment["ConnectionStrings__RuntimeConnection"]=runtime; start.Environment["ConnectionStrings__ReportingConnection"]=reporting; start.Environment["SeedSampleDataOnStartup"]="false";
    server=Process.Start(start)!; server.BeginOutputReadLine(); server.BeginErrorReadLine();
    using var client=new HttpClient(new HttpClientHandler{AllowAutoRedirect=false, CookieContainer=new()}) {BaseAddress=new Uri("http://127.0.0.1:5096")};
    for(int i=0;i<60;i++) {try {await client.GetAsync("/Account/Login");break;} catch(HttpRequestException){await Task.Delay(250);} }
    var unauth=await client.GetAsync("/Reports/OpenServices"); Check(unauth.StatusCode==HttpStatusCode.Redirect,"Rapor rotası oturum gerektirir");
    var login=await client.GetStringAsync("/Account/Login");
    var token=Regex.Match(login,"name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"").Groups[1].Value;
    var auth=await client.PostAsync("/Account/Login",new FormUrlEncodedContent(new Dictionary<string,string>{{"Email","admin@technicalservice.local"},{"Password",config["Seed:DefaultPassword"]??"DevPass123!"},{"__RequestVerificationToken",WebUtility.HtmlDecode(token)}}));
    Check(auth.StatusCode==HttpStatusCode.Redirect,"DB sahibi olmayan bağlantıyla gerçek Identity girişi");
    foreach(var route in new[]{"OpenServices","TechnicianWorkload","LowStock","CustomerHistory","MonthlyTotals","MaskedCustomers"})
        Check((await client.GetAsync("/Reports/"+route)).StatusCode==HttpStatusCode.OK,"Rapor Razor HTTP 200: "+route);
    Check((await client.GetAsync("/SpareParts")).StatusCode==HttpStatusCode.OK && (await client.GetAsync("/ServiceOrders/Details/"+openId)).StatusCode==HttpStatusCode.OK,"Mevcut stok/servis ekranları sınırlı bağlantıyla çalışır");
    var invalid=await client.GetStringAsync("/Reports/MonthlyTotals?from=2032-02-01&to=2032-01-01");
    Check(WebUtility.HtmlDecode(invalid).Contains("Başlangıç tarihi bitişten sonra olamaz."),"Geçersiz rapor tarih aralığı güvenle gösterilir");
    var maskedHtml=await client.GetStringAsync("/Reports/MaskedCustomers?customerId="+customer.Id);
    Check(!maskedHtml.Contains(customer.Phone) && !maskedHtml.Contains(customer.Email!),"Maskeli HTTP raporu ham iletişim bilgisi içermez");
    foreach(var (email,route) in new[]{("teknisyen@technicalservice.local","OpenServices"),("danisman@technicalservice.local","LowStock")})
    {
        using var roleClient=new HttpClient(new HttpClientHandler{AllowAutoRedirect=false,CookieContainer=new()}) {BaseAddress=client.BaseAddress};
        var form=await roleClient.GetStringAsync("/Account/Login");
        var csrf=Regex.Match(form,"name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"").Groups[1].Value;
        var signIn=await roleClient.PostAsync("/Account/Login",new FormUrlEncodedContent(new Dictionary<string,string>{{"Email",email},{"Password",config["Seed:DefaultPassword"]??"DevPass123!"},{"__RequestVerificationToken",WebUtility.HtmlDecode(csrf)}}));
        Check(signIn.StatusCode==HttpStatusCode.Redirect,"Rapor rol kontrolü için giriş: "+email);
        var response=await roleClient.GetAsync("/Reports/"+route);
        Check(response.StatusCode==HttpStatusCode.Redirect && response.Headers.Location!.ToString().Contains("AccessDenied"),"Rapor HTTP rol erişim reddi: "+route);
    }
    if(args.Contains("--configure"))
    {
        var secrets=new ProcessStartInfo("/usr/local/share/dotnet/dotnet") {RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true};
        foreach(var a in new[]{"user-secrets","set","--project","TechnicalService"}) secrets.ArgumentList.Add(a);
        using var process=Process.Start(secrets)!;
        await process.StandardInput.WriteAsync(JsonSerializer.Serialize(new Dictionary<string,string>{{"ConnectionStrings:RuntimeConnection",runtime},{"ConnectionStrings:ReportingConnection",reporting}}));
        process.StandardInput.Close(); await process.WaitForExitAsync();
        Check(process.ExitCode==0,"Sınırlı runtime/report bağlantıları user-secrets içine kaydedildi");
    }
}
finally
{
    if(server is not null) {if(!server.HasExited)server.Kill(true); await server.WaitForExitAsync(); server.Dispose();}
    await db.StockMovements.Where(m=>m.SparePartId==part.Id).ExecuteDeleteAsync();
    await db.PartUsages.Where(p=>p.SparePartId==part.Id).ExecuteDeleteAsync();
    await db.ServiceOperations.Where(o=>orderIds.Contains(o.ServiceOrderId)).ExecuteDeleteAsync();
    await db.ServiceStatusHistories.Where(h=>orderIds.Contains(h.ServiceOrderId)).ExecuteDeleteAsync();
    await db.ServiceOrders.Where(o=>orderIds.Contains(o.Id)).ExecuteDeleteAsync();
    await db.Devices.Where(d=>d.Id==device.Id).ExecuteDeleteAsync();
    await db.Customers.Where(c=>c.Id==customer.Id).ExecuteDeleteAsync();
    await db.SpareParts.Where(p=>p.Id==part.Id).ExecuteDeleteAsync();
}
