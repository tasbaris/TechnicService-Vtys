using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Npgsql;

var output=Path.GetFullPath(args.FirstOrDefault()??"docs/performance/day17-results.md");
await using var database=new IsolatedDatabase();
await database.InitializeAsync("20261215000000_Reports");
await using var db=database.Open(false);
await db.Database.ExecuteSqlRawAsync("""
 INSERT INTO "AspNetUsers" ("Id","FirstName","LastName","IsActive","CreatedAt","EmailConfirmed","PhoneNumberConfirmed","TwoFactorEnabled","LockoutEnabled","AccessFailedCount")
 SELECT 'perf-tech-'||g,'Perf',g::text,true,now(),true,false,false,false,0 FROM generate_series(0,49) g;
 INSERT INTO "Customers" ("Id","FirstName","LastName","Phone","IsActive","CreatedAt") SELECT g,'Perf',g::text,'050'||lpad(g::text,8,'0'),true,now() FROM generate_series(2,1000) g;
 INSERT INTO "Devices" ("Id","CustomerId","DeviceType","Brand","Model","IsActive","CreatedAt") SELECT g,g,'Laptop','Perf',g::text,true,now() FROM generate_series(2,1000) g;
 INSERT INTO "ServiceOrders" ("DeviceId","TechnicianId","CreatedByUserId","Complaint","Status","OpenedAt")
 SELECT CASE WHEN g<=2000 THEN 1 ELSE 2+(g%999) END,'perf-tech-'||(g%50),'verify-admin','Performance fixture',CASE WHEN g%3=0 THEN 'Inspecting' ELSE 'Accepted' END,
 timestamptz '2026-01-01 00:00:00+00'+(g%365)*interval '1 day' FROM generate_series(1,10000) g;
 INSERT INTO "ServiceStatusHistories" ("ServiceOrderId","NewStatus","ChangedByUserId","ChangedAt") SELECT "Id","Status",'verify-admin',"OpenedAt" FROM "ServiceOrders";
 INSERT INTO "ServiceOperations" ("ServiceOrderId","OperationTypeId","PerformedByUserId","Description","AppliedLaborPrice","CreatedAt") SELECT "Id",1,'verify-tech','Fixture labor',25,"OpenedAt" FROM "ServiceOrders" WHERE "Id"%2=0;
 INSERT INTO "SpareParts" ("Id","PartCode","Name","UnitPrice","StockQuantity","CriticalStockThreshold","IsActive","CreatedAt") SELECT g,'PERF-'||g,'Part '||g,10,0,5,true,now() FROM generate_series(1,100) g;
 INSERT INTO "StockMovements" ("SparePartId","MovementType","QuantityChange","PerformedByUserId","CreatedAt")
 SELECT CASE WHEN g<=5000 THEN 1 ELSE 2+(g%99) END,'StockIn',1,'verify-admin',timestamptz '2026-01-01 00:00:00+00'+g*interval '1 minute' FROM generate_series(1,10000) g;
 UPDATE "SpareParts" p SET "StockQuantity"=(SELECT count(*)::integer FROM "StockMovements" m WHERE m."SparePartId"=p."Id");
 ANALYZE;
 """);
var queries=new Dictionary<string,string>
{
 ["Teknisyen/durum/tarih"]="SELECT \"Id\",\"ServiceNumber\",\"OpenedAt\" FROM \"ServiceOrders\" WHERE \"TechnicianId\"='perf-tech-3' AND \"Status\"='Inspecting' AND \"OpenedAt\">=timestamptz '2026-01-01' ORDER BY \"OpenedAt\" DESC,\"Id\" DESC LIMIT 25",
 ["Cihaz geçmişi"]="SELECT \"Id\",\"ServiceNumber\",\"OpenedAt\" FROM \"ServiceOrders\" WHERE \"DeviceId\"=1 ORDER BY \"OpenedAt\" DESC,\"Id\" DESC LIMIT 25",
 ["Stok hareketleri"]="SELECT \"Id\",\"QuantityChange\",\"CreatedAt\" FROM \"StockMovements\" WHERE \"SparePartId\"=1 ORDER BY \"CreatedAt\" DESC,\"Id\" DESC LIMIT 25"
};
await using var connection=new NpgsqlConnection(database.Owner);await connection.OpenAsync();
async Task<(double Median,string Plan)> Measure(string sql)
{
    var times=new List<double>();string plan="";
    // One warmup, then five runs of the same query and EXPLAIN ANALYZE; no forced planner settings.
    for(int i=0;i<6;i++)
    {
        await using var command=new NpgsqlCommand("EXPLAIN (ANALYZE,BUFFERS,FORMAT JSON) "+sql,connection);
        plan=(string)(await command.ExecuteScalarAsync())!;
        using var json=JsonDocument.Parse(plan);if(i>0)times.Add(json.RootElement[0].GetProperty("Execution Time").GetDouble());
    }
    times.Sort();return(times[2],plan);
}
var before=new Dictionary<string,(double Median,string Plan)>();
foreach(var (name,sql) in queries)before[name]=await Measure(sql);
await db.Database.MigrateAsync();
await db.Database.ExecuteSqlRawAsync("ANALYZE");
var after=new Dictionary<string,(double Median,string Plan)>();foreach(var (name,sql) in queries)after[name]=await Measure(sql);
Directory.CreateDirectory(Path.GetDirectoryName(output)!);
var report=new StringBuilder("# Gün 17 gerçek PostgreSQL performans ölçümü\n\n");
report.AppendLine($"Ölçüm UTC: {DateTime.UtcNow:O}. Ortam: {System.Runtime.InteropServices.RuntimeInformation.OSDescription}; .NET {Environment.Version}; PostgreSQL {connection.PostgreSqlVersion}.\n");
report.AppendLine("Ayrı geçici veritabanı: 10.000 servis, 1.000 müşteri/cihaz, 50 ek teknisyen, 5.000 işçilik, 10.000 durum geçmişi ve 10.000 stok hareketi. Cihaz 1 üzerinde 2.008 servis; parça 1 üzerinde 5.000 hareket yoğunluğu var. Gerçek sorgu desenleri (teknisyen/durum/tarih, cihaz geçmişi, stok hareketi); sınırlı kolon seçimi ve LIMIT 25. Önce ve sonra aynı veri, ANALYZE, bir ısınma + beş ölçüm; EXPLAIN ANALYZE Execution Time medyanı. Planner ayarları zorlanmadı.\n");
report.AppendLine("| Sorgu | Önce (ms) | Sonra (ms) | Önce / sonra |\n|---|---:|---:|---:|");
foreach(var name in queries.Keys) report.AppendLine(FormattableString.Invariant($"| {name} | {before[name].Median:F3} | {after[name].Median:F3} | {before[name].Median/after[name].Median:F2}x |"));
report.AppendLine("\nYeni bileşik indeksler: (TechnicianId, Status, OpenedAt DESC, Id DESC), (DeviceId, OpenedAt DESC, Id DESC), (SparePartId, CreatedAt DESC, Id DESC). Eşitlik filtrelerinden sonra sıralama ve LIMIT desteklenir. Aynı FK önekini karşılayan üç tek kolonlu indeks bileşik indekslerle değiştirilir; Status ve OpenedAt indeksleri korunur. Ek indeksler yazma/depolama maliyeti getirir; bu sonuç yalnızca bu veri dağılımı ve sıcak önbellek ölçümüdür. Uçtan uca HTTP veya farklı donanım için hız garantisi değildir.\n");
foreach(var (name,sql) in queries)
{
    report.AppendLine($"## {name}\n\n```sql\n{sql}\n```\n\nÖnce:\n```json\n{before[name].Plan}\n```\n\nSonra:\n```json\n{after[name].Plan}\n```\n");
}
await File.WriteAllTextAsync(output,report.ToString().TrimEnd()+"\n");Console.WriteLine("Performance evidence written: "+output);
