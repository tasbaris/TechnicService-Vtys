using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TechnicalService.Models.Entities;
using TechnicalService.Models.Enums;

namespace TechnicalService.Data.Configurations;

public class ServiceOrderConfiguration : IEntityTypeConfiguration<ServiceOrder>
{
    public void Configure(EntityTypeBuilder<ServiceOrder> builder)
    {
        builder.ToTable("ServiceOrders", table =>
        {
            table.HasCheckConstraint(
                "CK_ServiceOrders_Complaint_NotBlank",
                """length(btrim("Complaint")) > 0""");

            table.HasCheckConstraint(
                "CK_ServiceOrders_Status_Valid",
                """
                "Status" IN ('Accepted', 'Inspecting', 'WaitingForPart', 'Repairing', 'Completed', 'Delivered', 'Cancelled')
                """);

            table.HasCheckConstraint(
                "CK_ServiceOrders_CompletedAt_After_OpenedAt",
                """
                "CompletedAt" IS NULL OR "CompletedAt" >= "OpenedAt"
                """);

            table.HasCheckConstraint(
                "CK_ServiceOrders_DeliveredAt_After_CompletedAt",
                """
                "DeliveredAt" IS NULL OR ("CompletedAt" IS NOT NULL AND "DeliveredAt" >= "CompletedAt")
                """);

            table.HasCheckConstraint(
                "CK_ServiceOrders_CancelledAt_After_OpenedAt",
                """
                "CancelledAt" IS NULL OR "CancelledAt" >= "OpenedAt"
                """);

            table.HasCheckConstraint(
                "CK_ServiceOrders_Status_Dates",
                """
                ("Status" = 'Completed' AND "CompletedAt" IS NOT NULL AND "DeliveredAt" IS NULL AND "CancelledAt" IS NULL) OR ("Status" = 'Delivered' AND "CompletedAt" IS NOT NULL AND "DeliveredAt" IS NOT NULL AND "CancelledAt" IS NULL) OR ("Status" = 'Cancelled' AND "CancelledAt" IS NOT NULL AND "CompletedAt" IS NULL AND "DeliveredAt" IS NULL) OR ("Status" IN ('Accepted', 'Inspecting', 'WaitingForPart', 'Repairing') AND "CompletedAt" IS NULL AND "DeliveredAt" IS NULL AND "CancelledAt" IS NULL)
                """);

            table.HasCheckConstraint(
                "CK_ServiceOrders_Technician_Required_After_Acceptance",
                """
                "Status" IN ('Accepted', 'Cancelled') OR "TechnicianId" IS NOT NULL
                """);

            table.HasCheckConstraint(
                "CK_ServiceOrders_Diagnosis_Required_When_Completed",
                """
                "Status" NOT IN ('Completed', 'Delivered') OR ("Diagnosis" IS NOT NULL AND length(btrim("Diagnosis")) > 0)
                """);
        });

        builder.HasKey(s => s.Id);

        builder.Property(s => s.ServiceNumber)
            .IsRequired()
            .HasMaxLength(30)
            .HasDefaultValueSql("'SRV-' || LPAD(nextval('service_order_number_seq')::text, 6, '0')")
            .ValueGeneratedOnAdd();

        builder.HasAlternateKey(s => s.ServiceNumber)
            .HasName("UQ_ServiceOrders_ServiceNumber");

        builder.Property(s => s.CreatedByUserId)
            .IsRequired();

        builder.Property(s => s.Complaint)
            .IsRequired()
            .HasMaxLength(2000);

        builder.Property(s => s.Diagnosis)
            .HasMaxLength(4000);

        builder.Property(s => s.CancellationReason)
            .HasMaxLength(1000);

        builder.Property(s => s.Status)
            .IsRequired()
            .HasConversion<string>()
            .HasMaxLength(32)
            .HasDefaultValue(ServiceStatus.Accepted)
            .HasSentinel((ServiceStatus)0);

        builder.Property(s => s.OpenedAt)
            .IsRequired()
            .HasColumnType("timestamp with time zone")
            .HasDefaultValueSql("CURRENT_TIMESTAMP");

        builder.Property(s => s.CompletedAt)
            .HasColumnType("timestamp with time zone");

        builder.Property(s => s.DeliveredAt)
            .HasColumnType("timestamp with time zone");

        builder.Property(s => s.CancelledAt)
            .HasColumnType("timestamp with time zone");

        builder.Property(s => s.RowVersion)
            .IsRowVersion();

        builder.HasIndex(s => s.Status);
        builder.HasIndex(s => s.OpenedAt);
        builder.HasIndex(s => new { s.TechnicianId, s.Status, s.OpenedAt, s.Id }).IsDescending(false, false, true, true);
        builder.HasIndex(s => new { s.DeviceId, s.OpenedAt, s.Id }).IsDescending(false, true, true);

        builder.HasOne(s => s.Device)
            .WithMany(d => d.ServiceOrders)
            .HasForeignKey(s => s.DeviceId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(s => s.Technician)
            .WithMany(u => u.AssignedServiceOrders)
            .HasForeignKey(s => s.TechnicianId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(s => s.CreatedByUser)
            .WithMany(u => u.CreatedServiceOrders)
            .HasForeignKey(s => s.CreatedByUserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
