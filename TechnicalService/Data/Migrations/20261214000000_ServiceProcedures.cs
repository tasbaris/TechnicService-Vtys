using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
namespace TechnicalService.Data.Migrations;

[DbContext(typeof(ApplicationDbContext))]
[Migration("20261214000000_ServiceProcedures")]
public sealed class ServiceProcedures : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        using var stream = typeof(ServiceProcedures).Assembly.GetManifestResourceStream("TechnicalService.Data.Sql.ServiceProcedures.sql")!;
        using var reader = new StreamReader(stream);
        migrationBuilder.Sql(reader.ReadToEnd());
    }
    protected override void Down(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        DROP PROCEDURE sp_complete_service(integer,text);
        DROP PROCEDURE sp_use_spare_part(integer,integer,integer,text);
        DROP FUNCTION fn_service_duration_hours(integer);
        DROP FUNCTION fn_service_total(integer);
        """);
}
