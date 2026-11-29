using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TechnicalService.Models.Entities;

namespace TechnicalService.Data.Configurations;

public class SparePartConfiguration : IEntityTypeConfiguration<SparePart>
{
    public void Configure(EntityTypeBuilder<SparePart> builder)
    {
        builder.ToTable("SpareParts", table =>
        {
            table.HasCheckConstraint("CK_SpareParts_PartCode_NotBlank", """length(btrim("PartCode")) > 0""");
            table.HasCheckConstraint("CK_SpareParts_Name_NotBlank", """length(btrim("Name")) > 0""");
            table.HasCheckConstraint("CK_SpareParts_UnitPrice_NonNegative", """
                "UnitPrice" >= 0
                """);
            table.HasCheckConstraint("CK_SpareParts_StockQuantity_NonNegative", """
                "StockQuantity" >= 0
                """);
            table.HasCheckConstraint("CK_SpareParts_CriticalStockThreshold_NonNegative", """
                "CriticalStockThreshold" >= 0
                """);
        });

        builder.HasKey(sp => sp.Id);

        builder.Property(sp => sp.PartCode)
            .IsRequired()
            .HasMaxLength(50);

        builder.Property(sp => sp.Name)
            .IsRequired()
            .HasMaxLength(200);

        builder.Property(sp => sp.UnitPrice)
            .IsRequired()
            .HasColumnType("numeric(12,2)");

        builder.Property(sp => sp.StockQuantity)
            .IsRequired()
            .HasDefaultValue(0);

        builder.Property(sp => sp.CriticalStockThreshold)
            .IsRequired()
            .HasDefaultValue(0);

        builder.Property(sp => sp.IsActive)
            .IsRequired()
            .HasDefaultValue(true)
            .ValueGeneratedNever();

        builder.Property(sp => sp.CreatedAt)
            .IsRequired()
            .HasColumnType("timestamp with time zone")
            .HasDefaultValueSql("CURRENT_TIMESTAMP");

        builder.Property(sp => sp.RowVersion)
            .IsRowVersion();

        builder.HasIndex(sp => sp.PartCode)
            .IsUnique()
            .HasDatabaseName("UQ_SpareParts_PartCode");
    }
}
