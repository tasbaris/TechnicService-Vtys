using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
namespace TechnicalService.Data.Migrations;

[DbContext(typeof(ApplicationDbContext))]
[Migration("20261215000000_Reports")]
public sealed class Reports : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        using var stream = typeof(Reports).Assembly.GetManifestResourceStream("TechnicalService.Data.Sql.Reports.sql")!;
        using var reader = new StreamReader(stream);
        migrationBuilder.Sql(reader.ReadToEnd());
    }
    protected override void Down(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        DROP VIEW vw_masked_customers;
        DROP VIEW vw_monthly_service_totals;
        DROP VIEW vw_customer_service_history;
        DROP VIEW vw_low_stock_parts;
        DROP VIEW vw_technician_workload;
        DROP VIEW vw_open_services;
        """);
}
