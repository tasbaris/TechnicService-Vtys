using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TechnicalService.Models.Entities;

namespace TechnicalService.Data.Configurations;

public class DeviceConfiguration : IEntityTypeConfiguration<Device>
{
    public void Configure(EntityTypeBuilder<Device> builder)
    {
        builder.ToTable("Devices", table =>
        {
            table.HasCheckConstraint("CK_Devices_DeviceType_NotBlank", """length(btrim("DeviceType")) > 0""");
            table.HasCheckConstraint("CK_Devices_Brand_NotBlank", """length(btrim("Brand")) > 0""");
            table.HasCheckConstraint("CK_Devices_Model_NotBlank", """length(btrim("Model")) > 0""");
            table.HasCheckConstraint("CK_Devices_SerialNumber_NotBlank", """
                "SerialNumber" IS NULL OR length(btrim("SerialNumber")) > 0
                """);
        });

        builder.HasKey(d => d.Id);

        builder.Property(d => d.DeviceType)
            .IsRequired()
            .HasMaxLength(80);

        builder.Property(d => d.Brand)
            .IsRequired()
            .HasMaxLength(80);

        builder.Property(d => d.Model)
            .IsRequired()
            .HasMaxLength(120);

        builder.Property(d => d.SerialNumber)
            .HasMaxLength(100);

        builder.Property(d => d.IsActive)
            .IsRequired()
            .HasDefaultValue(true)
            .ValueGeneratedNever();

        builder.Property(d => d.CreatedAt)
            .IsRequired()
            .HasColumnType("timestamp with time zone")
            .HasDefaultValueSql("CURRENT_TIMESTAMP");

        builder.HasIndex(d => d.SerialNumber)
            .IsUnique()
            .HasFilter("""
                "SerialNumber" IS NOT NULL
                """)
            .HasDatabaseName("IX_Devices_SerialNumber");

        builder.HasOne(d => d.Customer)
            .WithMany(c => c.Devices)
            .HasForeignKey(d => d.CustomerId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
