using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TechnicalService.Models.Entities;

namespace TechnicalService.Data.Configurations;

public class ServiceOperationConfiguration : IEntityTypeConfiguration<ServiceOperation>
{
    public void Configure(EntityTypeBuilder<ServiceOperation> builder)
    {
        builder.ToTable("ServiceOperations", table =>
        {
            table.HasCheckConstraint("CK_ServiceOperations_Description_NotBlank", """length(btrim("Description")) > 0""");
            table.HasCheckConstraint("CK_ServiceOperations_AppliedLaborPrice_NonNegative", """
                "AppliedLaborPrice" >= 0
                """);
        });

        builder.HasKey(so => so.Id);

        builder.Property(so => so.PerformedByUserId)
            .IsRequired();

        builder.Property(so => so.Description)
            .IsRequired()
            .HasMaxLength(1000);

        builder.Property(so => so.AppliedLaborPrice)
            .IsRequired()
            .HasColumnType("numeric(12,2)");

        builder.Property(so => so.CreatedAt)
            .IsRequired()
            .HasColumnType("timestamp with time zone")
            .HasDefaultValueSql("CURRENT_TIMESTAMP");

        builder.HasOne(so => so.ServiceOrder)
            .WithMany(s => s.ServiceOperations)
            .HasForeignKey(so => so.ServiceOrderId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(so => so.OperationType)
            .WithMany(ot => ot.ServiceOperations)
            .HasForeignKey(so => so.OperationTypeId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(so => so.PerformedByUser)
            .WithMany(u => u.PerformedOperations)
            .HasForeignKey(so => so.PerformedByUserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
