using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TechnicalService.Models.Entities;

namespace TechnicalService.Data.Configurations;

public class StockMovementConfiguration : IEntityTypeConfiguration<StockMovement>
{
    public void Configure(EntityTypeBuilder<StockMovement> builder)
    {
        builder.ToTable("StockMovements", table =>
        {
            table.HasCheckConstraint(
                "CK_StockMovements_MovementType_Valid",
                """
                "MovementType" IN ('StockIn', 'PartUsage')
                """);

            table.HasCheckConstraint(
                "CK_StockMovements_QuantityChange_NonZero",
                """
                "QuantityChange" <> 0
                """);

            table.HasCheckConstraint(
                "CK_StockMovements_Direction_Consistent",
                """
                ("MovementType" = 'StockIn' AND "QuantityChange" > 0 AND "PartUsageId" IS NULL) OR ("MovementType" = 'PartUsage' AND "QuantityChange" < 0 AND "PartUsageId" IS NOT NULL)
                """);
        });

        builder.HasKey(sm => sm.Id);
        builder.HasIndex(sm => new { sm.SparePartId, sm.CreatedAt, sm.Id }).IsDescending(false, true, true);

        builder.Property(sm => sm.MovementType)
            .IsRequired()
            .HasConversion<string>()
            .HasMaxLength(32);

        builder.Property(sm => sm.QuantityChange)
            .IsRequired();

        builder.Property(sm => sm.PerformedByUserId)
            .IsRequired();

        builder.Property(sm => sm.Note)
            .HasMaxLength(500);

        builder.Property(sm => sm.CreatedAt)
            .IsRequired()
            .HasColumnType("timestamp with time zone")
            .HasDefaultValueSql("CURRENT_TIMESTAMP");

        builder.HasIndex(sm => sm.PartUsageId)
            .IsUnique()
            .HasFilter("""
                "PartUsageId" IS NOT NULL
                """)
            .HasDatabaseName("IX_StockMovements_PartUsageId");

        builder.HasOne(sm => sm.SparePart)
            .WithMany(sp => sp.StockMovements)
            .HasForeignKey(sm => sm.SparePartId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(sm => sm.PartUsage)
            .WithOne(pu => pu.StockMovement)
            .HasForeignKey<StockMovement>(sm => sm.PartUsageId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(sm => sm.PerformedByUser)
            .WithMany(u => u.StockMovements)
            .HasForeignKey(sm => sm.PerformedByUserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
