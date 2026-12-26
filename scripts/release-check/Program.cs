using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Security.Claims;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using TechnicalService.Data;
using TechnicalService.Models.Enums;

const string DemoPassword="DemoService123!";
var evidence=new List<string>();
void Check(bool condition,string name){if(!condition)throw new Exception(name);evidence.Add(name);Console.WriteLine("PASS: "+name);}
async Task Run(string executable,IEnumerable<string> arguments,string? connection=null)
{
    var start=new ProcessStartInfo(executable){RedirectStandardOutput=true,RedirectStandardError=true};
    foreach(var argument in arguments)start.ArgumentList.Add(argument);
    if(connection is not null)
    {
        var c=new NpgsqlConnectionStringBuilder(connection);
        start.Environment["PGHOST"]=c.Host;start.Environment["PGPORT"]=c.Port.ToString();start.Environment["PGUSER"]=c.Username;start.Environment["PGPASSWORD"]=c.Password;
    }
    using var process=Process.Start(start)!;var output=process.StandardOutput.ReadToEndAsync();var error=process.StandardError.ReadToEndAsync();
    await process.WaitForExitAsync();await output;
    if(process.ExitCode!=0)throw new Exception(Path.GetFileName(executable)+" failed: "+await error);
}
ProcessStartInfo App(string owner,string runtime,string reporting,params string[] arguments)
{
    var start=new ProcessStartInfo("/usr/local/share/dotnet/dotnet"){WorkingDirectory=Path.GetFullPath("TechnicalService"),RedirectStandardOutput=true,RedirectStandardError=true};
    start.ArgumentList.Add("bin/Debug/net10.0/TechnicalService.dll");foreach(var a in arguments)start.ArgumentList.Add(a);
    start.Environment["ASPNETCORE_ENVIRONMENT"]="Development";start.Environment["ConnectionStrings__DefaultConnection"]=owner;
    start.Environment["ConnectionStrings__RuntimeConnection"]=runtime;start.Environment["ConnectionStrings__ReportingConnection"]=reporting;
    start.Environment["Seed__DefaultPassword"]=DemoPassword;start.Environment["SeedSampleDataOnStartup"]="false";return start;
}
async Task Seed(string connection)
{
    using var process=Process.Start(App(connection,connection,connection,"--seed"))!;
    var stdout=process.StandardOutput.ReadToEndAsync();var stderr=process.StandardError.ReadToEndAsync();await process.WaitForExitAsync();await stdout;
    if(process.ExitCode!=0)throw new Exception("Seed failed: "+await stderr);
}
async Task<string> Counts(string connection)
{
    await using var db=new NpgsqlConnection(connection);await db.OpenAsync();var result=new List<string>();
    foreach(var table in new[]{"Customers","Devices","ServiceOrders","OperationTypes","ServiceOperations","SpareParts","PartUsages","StockMovements","ServiceStatusHistories","AspNetUsers","AspNetRoles","AspNetUserRoles"})
    {
        await using var cmd=new NpgsqlCommand($"SELECT count(*) FROM \"{table}\"",db);result.Add(table+"="+await cmd.ExecuteScalarAsync());
    }
    return string.Join(", ",result);
}
await using var source=new IsolatedDatabase();
await source.InitializeAsync(seedFixtures:false);
await Seed(source.Owner);var counts=await Counts(source.Owner);await Seed(source.Owner);
Check(counts==await Counts(source.Owner),"Boş DB migration kurulumu ve iki seed çalıştırması satır sayıları değişmez");
Directory.CreateDirectory("delivery");
await Run("/opt/homebrew/opt/postgresql@17/bin/pg_dump",new[]{"--dbname",source.Name,"--data-only","--inserts","--no-owner","--no-privileges","--exclude-table=public.\"__EFMigrationsHistory\"","--file","delivery/demo-data.sql"},source.Owner);
await File.WriteAllTextAsync("delivery/demo-data.sql",(await File.ReadAllTextAsync("delivery/demo-data.sql")).TrimEnd()+"\n");
Check(File.Exists("delivery/schema.sql") && new FileInfo("delivery/demo-data.sql").Length>0,"Tam şema SQL ve yalnızca temiz demo DB’den veri çıktısı");
await using var target=new IsolatedDatabase();await target.InitializeAsync(seedFixtures:false,migrate:false);
async Task Restore(string file)=>await Run("/opt/homebrew/bin/psql",new[]{"-X","-v","ON_ERROR_STOP=1","-d",target.Name,"-f",file},target.Owner);
await Restore("delivery/schema.sql");await Restore("delivery/schema.sql");await Restore("delivery/demo-data.sql");
Check(counts==await Counts(target.Owner),"İkinci boş DB’ye teslim SQL’leriyle kurulum; şema iki kez güvenle uygulanır");
await Seed(target.Owner);Check(counts==await Counts(target.Owner),"SQL demo verisinden sonra C# seed tekrarında mükerrer kayıt yok");
await target.RestrictAsync();
await using(var db=target.Open())
{
    Check((await db.Database.GetAppliedMigrationsAsync()).Count()==db.Database.GetMigrations().Count(),"Tüm migration geçmişi SQL kurulumunda mevcut");
    Check(await db.Users.CountAsync()==3 && await db.Roles.CountAsync()==3,"Üç demo kullanıcısı ve üç uygulama rolü hazır");
    var mismatches=await db.Database.SqlQuery<int>($"""
        SELECT count(*)::integer AS "Value" FROM "SpareParts" p
        WHERE p."StockQuantity" <> COALESCE((SELECT sum(m."QuantityChange") FROM "StockMovements" m WHERE m."SparePartId"=p."Id"),0)
        """).SingleAsync();
    Check(mismatches==0,"Demo stokları hareket toplamlarıyla mutabık");
}
await using(var connection=new NpgsqlConnection(target.Reporting))
{
    await connection.OpenAsync();
    try{await IsolatedDatabase.Execute(connection,"SELECT * FROM \"Customers\"");Check(false,"Rapor rolü ham müşteriden engellenir");}
    catch(PostgresException ex)when(ex.SqlState=="42501"){Check(true,"Rapor rolü ham müşteriden engellenir");}
    await IsolatedDatabase.Execute(connection,"SELECT * FROM vw_masked_customers");Check(true,"Rapor rolü maskeli view okuyabilir");
}
var probe=new TcpListener(IPAddress.Loopback,0);probe.Start();var port=((IPEndPoint)probe.LocalEndpoint).Port;probe.Stop();
var app=App(target.Owner,target.Runtime,target.Reporting);app.Environment["ASPNETCORE_URLS"]=$"http://127.0.0.1:{port}";
using var server=Process.Start(app)!;server.BeginOutputReadLine();server.BeginErrorReadLine();
try
{
    var address=new Uri($"http://127.0.0.1:{port}");
    using var admin=new Session(address,DemoPassword);using var advisor=new Session(address,DemoPassword);using var tech=new Session(address,DemoPassword);
    for(int i=0;i<100;i++){try{await admin.Client.GetAsync("/Account/Login");break;}catch(HttpRequestException){if(server.HasExited)throw new Exception("Server did not start");await Task.Delay(100);}}
    await admin.Login("admin@technicalservice.local");await advisor.Login("danisman@technicalservice.local");await tech.Login("teknisyen@technicalservice.local");
    Check(true,"SQL’den kurulan kullanıcılarla üç rol gerçek HTTP girişi");
    foreach(var path in new[]{"/Customers","/Devices","/SpareParts","/Users","/ServiceOrders","/Reports/OpenServices","/Reports/TechnicianWorkload","/Reports/LowStock","/Reports/CustomerHistory","/Reports/MonthlyTotals","/Reports/MaskedCustomers"})
        Check((await admin.Client.GetAsync(path)).StatusCode==HttpStatusCode.OK,"Sınırlı runtime/report bağlantılarıyla HTTP 200: "+path);
    await using var db=target.Open();
    var deviceId=await db.Devices.Where(d=>d.IsActive && d.Customer.IsActive).Select(d=>d.Id).FirstAsync();
    var techId=await db.Users.Where(u=>u.Email=="teknisyen@technicalservice.local").Select(u=>u.Id).SingleAsync();
    var partId=await db.SpareParts.Where(p=>p.IsActive && p.StockQuantity>0).Select(p=>p.Id).FirstAsync();
    var typeId=await db.OperationTypes.Where(p=>p.IsActive).Select(p=>p.Id).FirstAsync();
    var created=await advisor.Post("/ServiceOrders/Create",new(){{"DeviceId",deviceId.ToString()},{"Complaint","Day20-release-check"}});
    Check(created.StatusCode==HttpStatusCode.Redirect,"Danışman HTTP servis açılışı");
    var id=await db.ServiceOrders.Where(o=>o.Complaint=="Day20-release-check").Select(o=>o.Id).SingleAsync();
    foreach(var (client,action,fields) in new[]{
        (advisor,"Assign",new Dictionary<string,string>{{"Assignment.TechnicianId",techId}}),
        (tech,"ChangeStatus",new Dictionary<string,string>{{"Transition.Status","Inspecting"}}),
        (tech,"Diagnose",new Dictionary<string,string>{{"DiagnosisForm.Diagnosis","Teslim kontrolü"}}),
        (tech,"AddOperation",new Dictionary<string,string>{{"Operation.OperationTypeId",typeId.ToString()},{"Operation.Description","Demo işçilik"},{"Operation.AppliedLaborPrice","25"}}),
        (tech,"UsePart",new Dictionary<string,string>{{"Part.SparePartId",partId.ToString()},{"Part.Quantity","1"}}),
        (tech,"Complete",new Dictionary<string,string>()),
        (advisor,"Deliver",new Dictionary<string,string>())})
        Check((await client.Post($"/ServiceOrders/{action}/{id}",fields)).StatusCode==HttpStatusCode.Redirect,"Temiz kurulum HTTP akışı: "+action);
    var order=await db.ServiceOrders.AsNoTracking().SingleAsync(o=>o.Id==id);
    Check(order.Status==ServiceStatus.Delivered && order.DeliveredAt>=order.CompletedAt,"Ana akış teslim durumu ve tarihlerle tamamlandı");
    Check((await admin.Client.GetAsync("/ServiceOrders/Details/"+id)).StatusCode==HttpStatusCode.OK,"Teslim edilmiş detay ve toplam/süre fonksiyonları gösterilir");
    Check((await tech.Client.GetAsync("/Users")).Headers.Location!.ToString().Contains("AccessDenied"),"Teknisyen kullanıcı yönetimine erişemez");
    var mismatch=await db.Database.SqlQuery<int>($"""SELECT count(*)::integer AS "Value" FROM "SpareParts" p WHERE p."StockQuantity" <> COALESCE((SELECT sum(m."QuantityChange") FROM "StockMovements" m WHERE m."SparePartId"=p."Id"),0)""").SingleAsync();
    Check(mismatch==0,"Ana akış sonrası stok mutabakatı korunur");
}
finally{if(!server.HasExited)server.Kill(true);await server.WaitForExitAsync();}
var report=new StringBuilder("# Gün 20 temiz kurulum doğrulaması\n\n");
report.AppendLine("İki ayrı geçici PostgreSQL veritabanında çalıştırıldı. İlk DB migration + gerçek C# demo seed ile kuruldu; ikinci DB yalnızca teslim schema.sql/demo-data.sql dosyalarıyla kuruldu. Development demo parolası bu pakete özeldir; yerel user-secrets ve geliştirme verisi değiştirilmedi.\n");
report.AppendLine($"**{evidence.Count} kontrol geçti.**\n\nDemo satır sayıları:\n\n```text\n{counts}\n```\n");
foreach(var item in evidence)report.AppendLine("- PASS: "+item);
report.AppendLine("\nÜç demo oturumu, sınırlı runtime/report login'leri ve gerçek Kestrel kullanıldı. Geçici DB/login'ler dispose ile silinir. Bu kontrol insanlarla yapılacak 8–10 dakikalık sunum provasının yerine geçmez.");
await File.WriteAllTextAsync("docs/day20-clean-install-results.md",report.ToString().TrimEnd()+"\n");
Console.WriteLine("Clean installation verified; artifacts ready in delivery/.");
sealed class Session(Uri address,string password):IDisposable
{
    public HttpClient Client{get;}=new(new HttpClientHandler{AllowAutoRedirect=false,CookieContainer=new()}){BaseAddress=address};
    public async Task<HttpResponseMessage> Post(string route,Dictionary<string,string> values)
    {
        var page=await Client.GetAsync("/Account/Login");if(page.StatusCode==HttpStatusCode.Redirect)page=await Client.GetAsync("/");
        var html=await page.Content.ReadAsStringAsync();var token=Regex.Match(html,"name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"").Groups[1].Value;
        if(token.Length==0)throw new Exception("Antiforgery token missing");values["__RequestVerificationToken"]=WebUtility.HtmlDecode(token);
        return await Client.PostAsync(route,new FormUrlEncodedContent(values));
    }
    public async Task Login(string email){if((await Post("/Account/Login",new(){{"Email",email},{"Password",password}})).StatusCode!=HttpStatusCode.Redirect)throw new Exception("Demo login failed");}
    public void Dispose()=>Client.Dispose();
}
