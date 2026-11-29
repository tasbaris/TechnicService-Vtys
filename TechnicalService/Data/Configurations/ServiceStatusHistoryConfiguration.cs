using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TechnicalService.Models.Entities;

namespace TechnicalService.Data.Configurations;

public class ServiceStatusHistoryConfiguration : IEntityTypeConfiguration<ServiceStatusHistory>
{
    public void Configure(EntityTypeBuilder<ServiceStatusHistory> builder)
    {
        builder.ToTable("ServiceStatusHistories", table =>
        {
            table.HasCheckConstraint(
                "CK_ServiceStatusHistories_Statuses_Valid",
                """
                "NewStatus" IN ('Accepted', 'Inspecting', 'WaitingForPart', 'Repairing', 'Completed', 'Delivered', 'Cancelled') AND ("PreviousStatus" IS NULL OR ("PreviousStatus" IN ('Accepted', 'Inspecting', 'WaitingForPart', 'Repairing', 'Completed', 'Delivered', 'Cancelled') AND "PreviousStatus" <> "NewStatus"))
                """);
        });

        builder.HasKey(h => h.Id);

        builder.Property(h => h.PreviousStatus)
            .HasConversion<string>()
            .HasMaxLength(32);

        builder.Property(h => h.NewStatus)
            .IsRequired()
            .HasConversion<string>()
            .HasMaxLength(32);

        builder.Property(h => h.ChangedByUserId)
            .IsRequired();

        builder.Property(h => h.Note)
            .HasMaxLength(1000);

        builder.Property(h => h.ChangedAt)
            .IsRequired()
            .HasColumnType("timestamp with time zone")
            .HasDefaultValueSql("CURRENT_TIMESTAMP");

        builder.HasOne(h => h.ServiceOrder)
            .WithMany(s => s.StatusHistories)
            .HasForeignKey(h => h.ServiceOrderId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(h => h.ChangedByUser)
            .WithMany(u => u.StatusChanges)
            .HasForeignKey(h => h.ChangedByUserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
