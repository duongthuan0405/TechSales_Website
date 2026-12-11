using AfterSaleModule.Domain.Constants;
using AfterSaleModule.Domain.Enums;
using AfterSaleModule.Infrastructure.Persistence.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AfterSaleModule.Infrastructure.Persistence.Configurations;

internal sealed class RepairTicketConfiguration : IEntityTypeConfiguration<RepairTicketDbModel>
{
    public void Configure(EntityTypeBuilder<RepairTicketDbModel> builder)
    {
        builder.ToTable("RepairTicket");
        builder.Ignore(e => e.Status);
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).HasColumnType("uuid").ValueGeneratedNever();
        builder.Property(e => e.CustomerId).HasColumnType("uuid").IsRequired();
        builder.Property(e => e.ContactName).HasMaxLength(AfterSaleFieldLimits.ContactNameLength).IsRequired();
        builder.Property(e => e.ContactPhone).HasMaxLength(AfterSaleFieldLimits.ContactPhoneLength).IsRequired();
        builder.Property(e => e.ContactNote).HasColumnType("text");
        builder.Property(e => e.CreatedBy).HasColumnType("uuid").IsRequired();
        builder.Property(e => e.Note).HasColumnType("text");
        builder.Property(e => e.CreatedAt).HasColumnType("timestamp with time zone").IsRequired();
        builder.Property(e => e.UpdatedAt).HasColumnType("timestamp with time zone").IsRequired();
        builder.Property(e => e.CompletedAt).HasColumnType("timestamp with time zone");
        builder.HasIndex(e => new { e.CustomerId, e.CreatedAt });
    }
}
