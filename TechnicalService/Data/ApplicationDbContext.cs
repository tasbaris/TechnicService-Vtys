using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using TechnicalService.Models.Entities;
using TechnicalService.Models.Identity;

namespace TechnicalService.Data;

public class ApplicationDbContext : IdentityDbContext<ApplicationUser>
{
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
        : base(options)
    {
    }

    public DbSet<Customer> Customers => Set<Customer>();

    public DbSet<Device> Devices => Set<Device>();

    public DbSet<ServiceOrder> ServiceOrders => Set<ServiceOrder>();

    public DbSet<OperationType> OperationTypes => Set<OperationType>();

    public DbSet<ServiceOperation> ServiceOperations => Set<ServiceOperation>();

    public DbSet<SparePart> SpareParts => Set<SparePart>();

    public DbSet<PartUsage> PartUsages => Set<PartUsage>();

    public DbSet<StockMovement> StockMovements => Set<StockMovement>();

    public DbSet<ServiceStatusHistory> ServiceStatusHistories => Set<ServiceStatusHistory>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.HasSequence<long>("service_order_number_seq")
            .StartsAt(1)
            .IncrementsBy(1);

        builder.ApplyConfigurationsFromAssembly(typeof(ApplicationDbContext).Assembly);
    }
}
