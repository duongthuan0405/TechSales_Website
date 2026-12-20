using AfterSaleModule.Domain.Constants;
using AfterSaleModule.Domain.Enums;
using AfterSaleModule.Infrastructure.Persistence.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AfterSaleModule.Infrastructure.Persistence.Configurations;

internal sealed class RepairTicketItemConfiguration : IEntityTypeConfiguration<RepairTicketItemDbModel>
{
    public void Configure(EntityTypeBuilder<RepairTicketItemDbModel> builder)
    {
        builder.ToTable("RepairTicketItem", table => table.HasCheckConstraint("CK_RepairTicketItem_TotalAmount", "\"TotalAmount\" IS NULL OR \"TotalAmount\" >= 0"));
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).HasColumnType("uuid").ValueGeneratedNever();
        builder.Property(e => e.RepairTicketId).HasColumnType("uuid").IsRequired();
        builder.Property(e => e.OrderId).HasColumnType("uuid").IsRequired();
        builder.Property(e => e.ProductId).HasColumnType("uuid").IsRequired();
        builder.Property(e => e.CustomerApprovalRecordedBy).HasColumnType("uuid");
        builder.Property(e => e.ReviewedBy).HasColumnType("uuid");
        builder.Property(e => e.StartedBy).HasColumnType("uuid");
        builder.Property(e => e.FinishedBy).HasColumnType("uuid");
        builder.Property(e => e.DeliveredBy).HasColumnType("uuid");
        builder.Property(e => e.ReviewedAt).HasColumnType("timestamp with time zone");
        builder.Property(e => e.StartedAt).HasColumnType("timestamp with time zone");
        builder.Property(e => e.ProblemDescription).HasColumnType("text").IsRequired();
        builder.Property(e => e.ReceivedCondition).HasColumnType("text").IsRequired();
        builder.Property(e => e.CheckingResult).HasColumnType("text");
        builder.Property(e => e.SolutionDescription).HasColumnType("text");
        builder.Property(e => e.UpdatedAt).HasColumnType("timestamp with time zone").IsRequired();
        builder.Property(e => e.CustomerApprovedAt).HasColumnType("timestamp with time zone");
        builder.Property(e => e.RepairFinishedAt).HasColumnType("timestamp with time zone");
        builder.Property(e => e.DeliveredToCustomerAt).HasColumnType("timestamp with time zone");
        builder.Property(e => e.CancellationReason).HasColumnType("text");
        builder.Property(e => e.CancelledBy).HasColumnType("uuid");
        builder.Property(e => e.CancelledAt).HasColumnType("timestamp with time zone");
        builder.Property(e => e.SerialNumber).HasMaxLength(AfterSaleFieldLimits.SerialNumberLength).IsRequired();
        builder.Property(e => e.Status).HasConversion<string>().HasMaxLength(AfterSaleFieldLimits.EnumLength).HasDefaultValue(RepairTicketItemStatus.CHECKING).IsRequired();
        builder.Property(e => e.RepairType).HasConversion<string>().HasMaxLength(AfterSaleFieldLimits.EnumLength);
        builder.Property(e => e.TotalAmount).HasColumnType("bigint");
        builder.HasIndex(e => new { e.RepairTicketId, e.ProductId, e.SerialNumber }).IsUnique();
        builder.HasIndex(e => new { e.ProductId, e.SerialNumber }).IsUnique()
            .HasDatabaseName("UX_RepairTicketItem_ActiveSerial")
            .HasFilter("\"Status\" IN ('CHECKING', 'IN_PROGRESS', 'READY_FOR_PICKUP')");
        builder.HasIndex(e => e.OrderId);
        builder.HasOne(e => e.RepairTicket).WithMany(e => e.Items)
            .HasForeignKey(e => e.RepairTicketId).OnDelete(DeleteBehavior.Restrict);
    }
}
