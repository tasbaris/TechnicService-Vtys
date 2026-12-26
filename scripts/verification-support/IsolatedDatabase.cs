using Microsoft.EntityFrameworkCore.Infrastructure;

using System.Diagnostics;
using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Npgsql;
using TechnicalService.Data;
using TechnicalService.Models.Entities;
using TechnicalService.Models.Identity;
using TechnicalService.Models.Enums;
using TechnicalService.Services.ServiceOrders;
using TechnicalService.Services.SpareParts;

public sealed class IsolatedDatabase : IAsyncDisposable
{
    public string Name { get; } = "technical_service_verify_" + Guid.NewGuid().ToString("N");
    public string Owner { get; private set; } = "";
    public string Runtime { get; private set; } = "";
    public string Reporting { get; private set; } = "";
    public const string Password = "IntegrationTest123!";
    public static ClaimsPrincipal Actor(string id, string role) => new(new ClaimsIdentity([new(ClaimTypes.NameIdentifier,id),new(ClaimTypes.Role,role)],"test"));
    public ClaimsPrincipal Admin => Actor("verify-admin","Admin");
    public ClaimsPrincipal Tech => Actor("verify-tech","Technician");
    private NpgsqlConnection? administrator;
    private readonly List<string> logins = [];
    public ApplicationDbContext Open(bool runtime = true) => new(new DbContextOptionsBuilder<ApplicationDbContext>().UseNpgsql(runtime ? Runtime : Owner).Options);
    public async Task InitializeAsync(string? targetMigration = null, bool seedFixtures = true, bool migrate = true)
    {
        var root=new DirectoryInfo(Directory.GetCurrentDirectory());
        while(root is not null && !Directory.Exists(Path.Combine(root.FullName,"TechnicalService")))root=root.Parent;
        if(root is null)throw new InvalidOperationException("Run from inside the repository.");
        Directory.SetCurrentDirectory(root.FullName);
        var config = new ConfigurationBuilder().AddUserSecrets<ApplicationDbContext>().AddEnvironmentVariables().Build();
        var connection = new NpgsqlConnectionStringBuilder(config.GetConnectionString("DefaultConnection"));
        administrator = new(new NpgsqlConnectionStringBuilder { Host="/tmp",Database="postgres",Username=Environment.UserName }.ConnectionString);
        await administrator.OpenAsync();
        var quote = new NpgsqlCommandBuilder();
        await Execute(administrator,$"CREATE DATABASE {quote.QuoteIdentifier(Name)} OWNER {quote.QuoteIdentifier(connection.Username!)}");
        connection.Database=Name; connection.Pooling=false; Owner=connection.ConnectionString; Runtime=Owner;
        if (!migrate) return;
        await using(var db=Open(false))
        {
            if(targetMigration is null) await db.Database.MigrateAsync();
            else await db.GetService<Microsoft.EntityFrameworkCore.Migrations.IMigrator>().MigrateAsync(targetMigration);
            if (!seedFixtures) return;
            foreach(var (role,id,email) in new[]{("Admin","verify-admin","admin@technicalservice.local"),("Advisor","verify-advisor","danisman@technicalservice.local"),("Technician","verify-tech","teknisyen@technicalservice.local"),("Technician","verify-other","other@technicalservice.local")})
            {
                if(!await db.Roles.AnyAsync(r=>r.Id==role)) db.Roles.Add(new(){Id=role,Name=role,NormalizedName=role.ToUpperInvariant()});
                var user=new ApplicationUser {Id=id,FirstName="Test",LastName=role,Email=email,NormalizedEmail=email.ToUpperInvariant(),UserName=email,NormalizedUserName=email.ToUpperInvariant(),EmailConfirmed=true,SecurityStamp=Guid.NewGuid().ToString(),ConcurrencyStamp=Guid.NewGuid().ToString()};
                user.PasswordHash=new PasswordHasher<ApplicationUser>().HashPassword(user,Password);
                db.Users.Add(user); db.UserRoles.Add(new(){UserId=id,RoleId=role}); await db.SaveChangesAsync();
            }
            db.Devices.Add(new(){DeviceType="Test",Brand="Test",Model="Test",Customer=new(){FirstName="Test",LastName="Customer",Phone="05991112233",Email="test@example.com"}});
            db.OperationTypes.Add(new(){Name="Test labor",DefaultLaborPrice=25}); await db.SaveChangesAsync();
        }
    }
    public async Task RestrictAsync()
    {
        var setup=new ProcessStartInfo("/opt/homebrew/bin/psql") {RedirectStandardOutput=true,RedirectStandardError=true};
        foreach(var a in new[]{"-d",Name,"-f","scripts/setup-db-permissions.sql"}) setup.ArgumentList.Add(a);
        using(var process=Process.Start(setup)!)
        {
            var output=process.StandardOutput.ReadToEndAsync(); var error=process.StandardError.ReadToEndAsync();
            await process.WaitForExitAsync(); await output;
            if(process.ExitCode!=0)throw new Exception("Permission setup failed: "+await error);
        }
        Runtime=await Login("app","technical_service_app"); Reporting=await Login("report","technical_service_report");
    }
    private async Task<string> Login(string suffix,string group)
    {
        var name=Name+"_"+suffix; var password=Convert.ToHexString(System.Security.Cryptography.RandomNumberGenerator.GetBytes(32));
        await Execute(administrator!,$"CREATE ROLE {name} LOGIN PASSWORD '{password}' NOSUPERUSER NOCREATEDB NOCREATEROLE INHERIT");
        logins.Add(name); await Execute(administrator!,$"GRANT {group} TO {name}");
        return new NpgsqlConnectionStringBuilder(Owner){Username=name,Password=password}.ConnectionString;
    }
    public static async Task Execute(NpgsqlConnection connection,string sql) { await using var command=new NpgsqlCommand(sql,connection); await command.ExecuteNonQueryAsync(); }
    public async Task<int> Order(bool diagnosis=true,bool labor=false)
    {
        await using var db=Open(); var s=new ServiceOrderService(db);
        var result=await s.CreateAsync(new(){DeviceId=1,Complaint="Integration fixture"},"verify-admin");
        if(!result.Succeeded)throw new Exception(result.ErrorMessage);
        var id=await db.ServiceOrders.Where(o=>o.ServiceNumber==result.Value).Select(o=>o.Id).SingleAsync();
        await s.AssignAsync(id,new(){TechnicianId="verify-tech"},Admin);
        await s.ChangeStatusAsync(id,new(){Status=ServiceStatus.Inspecting},Tech);
        if(diagnosis)await s.DiagnoseAsync(id,new(){Diagnosis="Diagnosis"},Tech);
        if(labor)await s.AddOperationAsync(id,new(){OperationTypeId=1,Description="Labor",AppliedLaborPrice=25},Tech);
        return id;
    }
    public async Task<int> Part(int quantity=1)
    {
        await using var db=Open();var part=new SparePart {PartCode=Guid.NewGuid().ToString("N"),Name="Fixture part",UnitPrice=10};
        db.SpareParts.Add(part); await db.SaveChangesAsync();
        if(quantity>0)await new SparePartService(db).AddStockAsync(part.Id,new(){Quantity=quantity},"verify-admin",default);
        return part.Id;
    }
    public async ValueTask DisposeAsync()
    {
        if(administrator is null)return;
        try
        {
            await Execute(administrator,$"DROP DATABASE IF EXISTS {Name} WITH (FORCE)");
            foreach(var role in logins)await Execute(administrator,$"DROP ROLE IF EXISTS {role}");
        }
        finally {await administrator.DisposeAsync();}
    }
}
