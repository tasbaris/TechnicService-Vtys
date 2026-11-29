using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TechnicalService.Models.Entities;

namespace TechnicalService.Data.Configurations;

public class CustomerConfiguration : IEntityTypeConfiguration<Customer>
{
    public void Configure(EntityTypeBuilder<Customer> builder)
    {
        builder.ToTable("Customers", table =>
        {
            table.HasCheckConstraint("CK_Customers_FirstName_NotBlank", """length(btrim("FirstName")) > 0""");
            table.HasCheckConstraint("CK_Customers_LastName_NotBlank", """length(btrim("LastName")) > 0""");
            table.HasCheckConstraint("CK_Customers_Phone_NotBlank", """length(btrim("Phone")) > 0""");
        });

        builder.HasKey(c => c.Id);

        builder.Property(c => c.FirstName)
            .IsRequired()
            .HasMaxLength(100);

        builder.Property(c => c.LastName)
            .IsRequired()
            .HasMaxLength(100);

        builder.Property(c => c.Phone)
            .IsRequired()
            .HasMaxLength(20);

        builder.Property(c => c.Email)
            .HasMaxLength(256);

        builder.Property(c => c.IsActive)
            .IsRequired()
            .HasDefaultValue(true)
            .ValueGeneratedNever();

        builder.Property(c => c.CreatedAt)
            .IsRequired()
            .HasColumnType("timestamp with time zone")
            .HasDefaultValueSql("CURRENT_TIMESTAMP");

        builder.HasIndex(c => c.Phone)
            .IsUnique()
            .HasDatabaseName("UQ_Customers_Phone");

        builder.HasIndex(c => c.Email)
            .IsUnique()
            .HasFilter("""
                "Email" IS NOT NULL
                """)
            .HasDatabaseName("IX_Customers_Email");
    }
}
