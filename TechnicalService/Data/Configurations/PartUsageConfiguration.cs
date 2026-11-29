using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TechnicalService.Models.Entities;

namespace TechnicalService.Data.Configurations;

public class PartUsageConfiguration : IEntityTypeConfiguration<PartUsage>
{
    public void Configure(EntityTypeBuilder<PartUsage> builder)
    {
        builder.ToTable("PartUsages", table =>
        {
            table.HasCheckConstraint("CK_PartUsages_Quantity_Positive", """
                "Quantity" > 0
                """);
            table.HasCheckConstraint("CK_PartUsages_UnitPriceAtUsage_NonNegative", """
                "UnitPriceAtUsage" >= 0
                """);
        });

        builder.HasKey(pu => pu.Id);

        builder.Property(pu => pu.UsedByUserId)
            .IsRequired();

        builder.Property(pu => pu.Quantity)
            .IsRequired();

        builder.Property(pu => pu.UnitPriceAtUsage)
            .IsRequired()
            .HasColumnType("numeric(12,2)");

        builder.Property(pu => pu.UsedAt)
            .IsRequired()
            .HasColumnType("timestamp with time zone")
            .HasDefaultValueSql("CURRENT_TIMESTAMP");

        builder.HasOne(pu => pu.ServiceOrder)
            .WithMany(s => s.PartUsages)
            .HasForeignKey(pu => pu.ServiceOrderId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(pu => pu.SparePart)
            .WithMany(sp => sp.PartUsages)
            .HasForeignKey(pu => pu.SparePartId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(pu => pu.UsedByUser)
            .WithMany(u => u.UsedParts)
            .HasForeignKey(pu => pu.UsedByUserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
