using Microsoft.EntityFrameworkCore;
using TechnicalService.ViewModels.Reports;
namespace TechnicalService.Data;

// Separate model and optional connection prevent report code from querying operational entities.
public sealed class ReportingDbContext(DbContextOptions<ReportingDbContext> options) : DbContext(options)
{
    protected override void OnModelCreating(ModelBuilder model)
    {
        model.Entity<OpenServiceRow>().HasNoKey().ToView("vw_open_services");
        model.Entity<WorkloadRow>().HasNoKey().ToView("vw_technician_workload");
        model.Entity<LowStockRow>().HasNoKey().ToView("vw_low_stock_parts");
        model.Entity<CustomerHistoryRow>().HasNoKey().ToView("vw_customer_service_history");
        model.Entity<MonthlyTotalRow>().HasNoKey().ToView("vw_monthly_service_totals");
        model.Entity<MaskedCustomerRow>().HasNoKey().ToView("vw_masked_customers");
    }
    public override int SaveChanges(bool acceptAllChangesOnSuccess) => throw new InvalidOperationException("Rapor bağlantısı salt okunurdur.");
    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default) => throw new InvalidOperationException("Rapor bağlantısı salt okunurdur.");
}
