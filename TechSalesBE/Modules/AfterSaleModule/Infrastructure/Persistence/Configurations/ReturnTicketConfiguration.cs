using AfterSaleModule.Domain.Constants;
using AfterSaleModule.Domain.Enums;
using AfterSaleModule.Infrastructure.Persistence.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AfterSaleModule.Infrastructure.Persistence.Configurations;

internal sealed class ReturnTicketConfiguration : IEntityTypeConfiguration<ReturnTicketDbModel>
{
    public void Configure(EntityTypeBuilder<ReturnTicketDbModel> builder)
    {
        builder.ToTable("ReturnTicket");
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).HasColumnType("uuid").ValueGeneratedNever();
        builder.Property(e => e.OrderId).HasColumnType("uuid").IsRequired();
        builder.Property(e => e.CustomerId).HasColumnType("uuid").IsRequired();
        builder.Property(e => e.ContactName).HasMaxLength(AfterSaleFieldLimits.ContactNameLength).IsRequired();
        builder.Property(e => e.ContactPhone).HasMaxLength(AfterSaleFieldLimits.ContactPhoneLength).IsRequired();
        builder.Property(e => e.ContactNote).HasColumnType("text");
        builder.Property(e => e.CreatedBy).HasColumnType("uuid").IsRequired();
        builder.Property(e => e.ReviewedBy).HasColumnType("uuid");
        builder.Property(e => e.ReasonDescription).HasColumnType("text").IsRequired();
        builder.Property(e => e.CreatedAt).HasColumnType("timestamp with time zone").IsRequired();
        builder.Property(e => e.UpdatedAt).HasColumnType("timestamp with time zone").IsRequired();
        builder.Property(e => e.ReviewedAt).HasColumnType("timestamp with time zone");
        builder.Property(e => e.CompletedAt).HasColumnType("timestamp with time zone");
        builder.Property(e => e.CompletedBy).HasColumnType("uuid");
        builder.Property(e => e.CancellationReason).HasColumnType("text");
        builder.Property(e => e.CancelledBy).HasColumnType("uuid");
        builder.Property(e => e.CancelledAt).HasColumnType("timestamp with time zone");
        builder.Property(e => e.Status).HasConversion<string>().HasMaxLength(AfterSaleFieldLimits.EnumLength).HasDefaultValue(ReturnTicketStatus.CHECKING).IsRequired();
        builder.HasIndex(e => new { e.CustomerId, e.CreatedAt });
        builder.HasIndex(e => e.OrderId);
    }
}
