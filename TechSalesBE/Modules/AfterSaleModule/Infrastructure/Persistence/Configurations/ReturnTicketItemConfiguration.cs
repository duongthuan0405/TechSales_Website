using AfterSaleModule.Domain.Constants;
using AfterSaleModule.Domain.Enums;
using AfterSaleModule.Infrastructure.Persistence.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AfterSaleModule.Infrastructure.Persistence.Configurations;

internal sealed class ReturnTicketItemConfiguration : IEntityTypeConfiguration<ReturnTicketItemDbModel>
{
    public void Configure(EntityTypeBuilder<ReturnTicketItemDbModel> builder)
    {
        builder.ToTable("ReturnTicketItem", table => table.HasCheckConstraint("CK_ReturnTicketItem_RefundAmount", "\"RefundAmount\" IS NULL OR \"RefundAmount\" >= 0"));
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).HasColumnType("uuid").ValueGeneratedNever();
        builder.Property(e => e.ReturnTicketId).HasColumnType("uuid").IsRequired();
        builder.Property(e => e.ProductId).HasColumnType("uuid").IsRequired();
        builder.Property(e => e.CheckingDescription).HasColumnType("text");
        builder.Property(e => e.InventoryProcessedAt).HasColumnType("timestamp with time zone");
        builder.Property(e => e.InventoryProcessedBy).HasColumnType("uuid");
        builder.Property(e => e.ReturnedToCustomerAt).HasColumnType("timestamp with time zone");
        builder.Property(e => e.ReturnedToCustomerBy).HasColumnType("uuid");
        builder.Property(e => e.SerialNumber).HasMaxLength(AfterSaleFieldLimits.SerialNumberLength).IsRequired();
        builder.Property(e => e.Decision).HasConversion<string>().HasMaxLength(AfterSaleFieldLimits.EnumLength).HasDefaultValue(ReturnItemDecision.PENDING).IsRequired();
        builder.Property(e => e.StockDisposition).HasConversion<string>().HasMaxLength(AfterSaleFieldLimits.EnumLength);
        builder.Property(e => e.RefundAmount).HasColumnType("bigint");
        builder.HasIndex(e => new { e.ReturnTicketId, e.ProductId, e.SerialNumber }).IsUnique();
        builder.HasOne(e => e.ReturnTicket).WithMany(e => e.Items)
            .HasForeignKey(e => e.ReturnTicketId).OnDelete(DeleteBehavior.Restrict);
    }
}
