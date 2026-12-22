using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using TechnicalService.Models.Enums;
using Xunit;

[Collection("postgres")]
public sealed class HttpWorkflowTests(DatabaseFixture fixture)
{
    [Fact]
    public async Task ExistingRazorForms_RunCompleteFlow_RejectInvalidUnauthorizedAndTokenlessRequests()
    {
        var database=fixture.Database;
        var portProbe=new TcpListener(IPAddress.Loopback,0);portProbe.Start();var port=((IPEndPoint)portProbe.LocalEndpoint).Port;portProbe.Stop();
        var start=new ProcessStartInfo("/usr/local/share/dotnet/dotnet") {WorkingDirectory=Path.GetFullPath("TechnicalService"),RedirectStandardOutput=true,RedirectStandardError=true};
        start.ArgumentList.Add("bin/Debug/net10.0/TechnicalService.dll");
        start.Environment["ASPNETCORE_ENVIRONMENT"]="Development";start.Environment["ASPNETCORE_URLS"]=$"http://127.0.0.1:{port}";
        start.Environment["ConnectionStrings__DefaultConnection"]=database.Owner;start.Environment["ConnectionStrings__RuntimeConnection"]=database.Runtime;
        start.Environment["ConnectionStrings__ReportingConnection"]=database.Reporting;start.Environment["SeedSampleDataOnStartup"]="false";start.Environment["Seed__DefaultPassword"]=IsolatedDatabase.Password;
        using var server=Process.Start(start)!;var logs=new ConcurrentQueue<string>();
        server.OutputDataReceived+=(_,e)=>{if(e.Data is not null)logs.Enqueue(e.Data);};server.ErrorDataReceived+=(_,e)=>{if(e.Data is not null)logs.Enqueue(e.Data);};server.BeginOutputReadLine();server.BeginErrorReadLine();
        try
        {
            var address=new Uri($"http://127.0.0.1:{port}");using var admin=new Session(address);using var tech=new Session(address);using var other=new Session(address);
            for(var i=0;i<80;i++) {try {await admin.Client.GetAsync("/Account/Login");break;}catch(HttpRequestException){if(server.HasExited)throw new Exception(string.Join('\n',logs));await Task.Delay(100);}}
            Assert.Equal(HttpStatusCode.Redirect,(await admin.Client.GetAsync("/ServiceOrders")).StatusCode);
            await admin.Login("admin@technicalservice.local");await tech.Login("teknisyen@technicalservice.local");await other.Login("other@technicalservice.local");
            var suffix=Guid.NewGuid().ToString("N");
            var customer=await admin.Post("/Customers/Create",new(){{"FirstName","HTTP"},{"LastName",suffix},{"Phone","059"+Random.Shared.Next(10000000,99999999)}});
            Assert.Equal(HttpStatusCode.Redirect,customer.StatusCode);var customerId=Id(customer);
            var device=await admin.Post("/Devices/Create",new(){{"CustomerId",customerId.ToString()},{"DeviceType","Laptop"},{"Brand","HTTP"},{"Model",suffix}});
            Assert.Equal(HttpStatusCode.Redirect,device.StatusCode);var deviceId=Id(device);
            var service=await admin.Post("/ServiceOrders/Create",new(){{"DeviceId",deviceId.ToString()},{"Complaint",suffix}});
            Assert.Equal(HttpStatusCode.Redirect,service.StatusCode);
            await using var db=database.Open();var id=await db.ServiceOrders.Where(o=>o.Complaint==suffix).Select(o=>o.Id).SingleAsync();
            var detail=$"/ServiceOrders/Details/{id}";
            foreach(var action in new[]{"Create","Assign","Diagnose","AddOperation","ChangeStatus","UsePart","Complete","Deliver"})
                Assert.Equal(HttpStatusCode.BadRequest,(await admin.Client.PostAsync($"/ServiceOrders/{action}/{id}",new FormUrlEncodedContent(new Dictionary<string,string>()))).StatusCode);
            Assert.Equal(HttpStatusCode.Redirect,(await admin.Post($"/ServiceOrders/Assign/{id}",new(){{"Assignment.TechnicianId","verify-tech"}})).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound,(await other.Client.GetAsync(detail)).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound,(await other.Post($"/ServiceOrders/Diagnose/{id}",new(){{"DiagnosisForm.Diagnosis","unauthorized"}})).StatusCode);
            Assert.Equal(HttpStatusCode.Redirect,(await tech.Post($"/ServiceOrders/ChangeStatus/{id}",new(){{"Transition.Status","Inspecting"}})).StatusCode);
            Assert.Equal(HttpStatusCode.Redirect,(await tech.Post($"/ServiceOrders/Diagnose/{id}",new(){{"DiagnosisForm.Diagnosis","HTTP diagnosis"}})).StatusCode);
            var invalid=await tech.Post($"/ServiceOrders/AddOperation/{id}",new(){{"Operation.OperationTypeId","1"},{"Operation.Description","preserve-this-input"},{"Operation.AppliedLaborPrice","-1"}});
            Assert.Equal(HttpStatusCode.OK,invalid.StatusCode);Assert.Contains("preserve-this-input",await invalid.Content.ReadAsStringAsync());
            Assert.Equal(HttpStatusCode.Redirect,(await tech.Post($"/ServiceOrders/AddOperation/{id}",new(){{"Operation.OperationTypeId","1"},{"Operation.Description","HTTP labor"},{"Operation.AppliedLaborPrice","25"}})).StatusCode);
            var part=await database.Part();
            var insufficient=await tech.Post($"/ServiceOrders/UsePart/{id}",new(){{"Part.SparePartId",part.ToString()},{"Part.Quantity","2"}});
            Assert.Equal(HttpStatusCode.OK,insufficient.StatusCode);Assert.Contains("Yetersiz stok",WebUtility.HtmlDecode(await insufficient.Content.ReadAsStringAsync()));
            Assert.False(await db.PartUsages.AnyAsync(p=>p.ServiceOrderId==id));
            Assert.Equal(HttpStatusCode.Redirect,(await tech.Post($"/ServiceOrders/UsePart/{id}",new(){{"Part.SparePartId",part.ToString()},{"Part.Quantity","1"}})).StatusCode);
            Assert.Equal(HttpStatusCode.Redirect,(await tech.Post($"/ServiceOrders/Complete/{id}",new())).StatusCode);
            var completedHtml=await tech.Client.GetStringAsync(detail);
            Assert.DoesNotContain("asp-action=",completedHtml);
            Assert.DoesNotContain("action=\"/ServiceOrders/UsePart/",completedHtml);
            Assert.DoesNotContain("action=\"/ServiceOrders/AddOperation/",completedHtml);
            var forbidden=await tech.Post($"/ServiceOrders/Deliver/{id}",new());Assert.Equal(HttpStatusCode.Redirect,forbidden.StatusCode);Assert.Contains("AccessDenied",forbidden.Headers.Location!.ToString());
            Assert.Equal(HttpStatusCode.Redirect,(await admin.Post($"/ServiceOrders/Deliver/{id}",new())).StatusCode);
            Assert.Equal(HttpStatusCode.OK,(await admin.Post($"/ServiceOrders/Deliver/{id}",new())).StatusCode);
            var order=await db.ServiceOrders.AsNoTracking().SingleAsync(o=>o.Id==id);Assert.Equal(ServiceStatus.Delivered,order.Status);
            Assert.Equal(1,await db.ServiceStatusHistories.CountAsync(h=>h.ServiceOrderId==id && h.NewStatus==ServiceStatus.Completed));
            Assert.Equal(1,await db.ServiceStatusHistories.CountAsync(h=>h.ServiceOrderId==id && h.NewStatus==ServiceStatus.Delivered));
            foreach(var report in new[]{"OpenServices","TechnicianWorkload","LowStock","CustomerHistory","MonthlyTotals","MaskedCustomers"})
                Assert.Equal(HttpStatusCode.OK,(await admin.Client.GetAsync("/Reports/"+report)).StatusCode);
            var mask=await admin.Client.GetStringAsync("/Reports/MaskedCustomers?customerId=1");Assert.DoesNotContain("05991112233",mask);Assert.DoesNotContain("test@example.com",mask);
            // Trigger an unexpected DB error after writes: MVC must log it and show a generic error.
            var failed=await database.Order();var failurePart=await database.Part(2);await using var owner=database.Open(false);
#pragma warning disable EF1002 // Test-only DDL embeds a database-generated integer, never user input.
            await owner.Database.ExecuteSqlRawAsync($"""
                CREATE FUNCTION verify_unexpected() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN
                IF NEW."SparePartId"={failurePart} THEN
                IF NEW."QuantityChange"=-2 THEN RAISE EXCEPTION 'FORCED_CONSTRAINT' USING ERRCODE='23514';
                ELSE RAISE EXCEPTION 'FORCED_INTERNAL_TEST' USING ERRCODE='XX000'; END IF;
                END IF; RETURN NEW; END $$;
                CREATE TRIGGER verify_unexpected BEFORE INSERT ON "StockMovements" FOR EACH ROW EXECUTE FUNCTION verify_unexpected();
                """);
#pragma warning restore EF1002
            try
            {
                var constraint=await tech.Post($"/ServiceOrders/UsePart/{failed}",new(){{"Part.SparePartId",failurePart.ToString()},{"Part.Quantity","2"}});
                Assert.Equal(HttpStatusCode.OK,constraint.StatusCode);var constraintHtml=await constraint.Content.ReadAsStringAsync();
                Assert.Contains("veritabanı kurallarına uygun değil",WebUtility.HtmlDecode(constraintHtml));
                Assert.DoesNotContain("FORCED_CONSTRAINT",constraintHtml);
                Assert.Matches("name=\"Part.Quantity\"[^>]*value=\"2\"",constraintHtml);
                Assert.Equal(2,await owner.SpareParts.Where(p=>p.Id==failurePart).Select(p=>p.StockQuantity).SingleAsync());
                var response=await tech.Post($"/ServiceOrders/UsePart/{failed}",new(){{"Part.SparePartId",failurePart.ToString()},{"Part.Quantity","1"}});
                Assert.Equal(HttpStatusCode.InternalServerError,response.StatusCode);var html=await response.Content.ReadAsStringAsync();
                Assert.DoesNotContain("FORCED_INTERNAL_TEST",html);Assert.DoesNotContain("Npgsql",html);
                Assert.False(await owner.PartUsages.AnyAsync(p=>p.SparePartId==failurePart));
                await Task.Delay(100);Assert.Contains(logs,line=>line.Contains("failed at") && line.Contains("/ServiceOrders/UsePart"));
            }
            finally {await owner.Database.ExecuteSqlRawAsync("DROP TRIGGER verify_unexpected ON \"StockMovements\"; DROP FUNCTION verify_unexpected();");}
        }
        finally {if(!server.HasExited)server.Kill(true);await server.WaitForExitAsync();}
    }
    private static int Id(HttpResponseMessage response)=>int.Parse(response.Headers.Location!.ToString().TrimEnd('/').Split('/').Last());
    private sealed class Session(Uri address) : IDisposable
    {
        public HttpClient Client {get;}=new(new HttpClientHandler{AllowAutoRedirect=false,CookieContainer=new()}){BaseAddress=address};
        public async Task<HttpResponseMessage> Post(string route,Dictionary<string,string> values)
        {
            var page=await Client.GetAsync("/Account/Login");
            if(page.StatusCode==HttpStatusCode.Redirect)page=await Client.GetAsync("/");
            var html=await page.Content.ReadAsStringAsync();
            var token=Regex.Match(html,"name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"").Groups[1].Value;
            // Signed-in Login GET redirects; use a regular page that contains the logout antiforgery form.
            if(token.Length==0)throw new Exception("Missing antiforgery token");
            values["__RequestVerificationToken"]=WebUtility.HtmlDecode(token);
            return await Client.PostAsync(route,new FormUrlEncodedContent(values));
        }
        public async Task Login(string email)
        {
            Assert.Equal(HttpStatusCode.Redirect,(await Post("/Account/Login",new(){{"Email",email},{"Password",IsolatedDatabase.Password}})).StatusCode);
        }
        public void Dispose()=>Client.Dispose();
    }
}
