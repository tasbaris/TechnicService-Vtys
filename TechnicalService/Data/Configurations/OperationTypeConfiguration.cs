using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TechnicalService.Models.Entities;

namespace TechnicalService.Data.Configurations;

public class OperationTypeConfiguration : IEntityTypeConfiguration<OperationType>
{
    public void Configure(EntityTypeBuilder<OperationType> builder)
    {
        builder.ToTable("OperationTypes", table =>
        {
            table.HasCheckConstraint("CK_OperationTypes_Name_NotBlank", """length(btrim("Name")) > 0""");
            table.HasCheckConstraint("CK_OperationTypes_DefaultLaborPrice_NonNegative", """
                "DefaultLaborPrice" >= 0
                """);
        });

        builder.HasKey(o => o.Id);

        builder.Property(o => o.Name)
            .IsRequired()
            .HasMaxLength(150);

        builder.Property(o => o.Description)
            .HasMaxLength(500);

        builder.Property(o => o.DefaultLaborPrice)
            .IsRequired()
            .HasColumnType("numeric(12,2)");

        builder.Property(o => o.IsActive)
            .IsRequired()
            .HasDefaultValue(true)
            .ValueGeneratedNever();

        builder.Property(o => o.CreatedAt)
            .IsRequired()
            .HasColumnType("timestamp with time zone")
            .HasDefaultValueSql("CURRENT_TIMESTAMP");

        builder.HasIndex(o => o.Name)
            .IsUnique()
            .HasDatabaseName("UQ_OperationTypes_Name");
    }
}
