using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ReportingModule.Infrastructure.Persistence.Models;

namespace ReportingModule.Infrastructure.Persistence.Configurations;

internal sealed class ActivityLogConfiguration : IEntityTypeConfiguration<ActivityLogDbModel>
{
    public void Configure(EntityTypeBuilder<ActivityLogDbModel> builder)
    {
        builder.ToTable("ActivityLog");
        builder.HasKey(log => log.Id);
        builder.Property(log => log.Id).HasColumnType("uuid").ValueGeneratedNever();
        builder.Property(log => log.OccurredAt).HasColumnType("timestamp with time zone").IsRequired();
        builder.Property(log => log.ActorUserId).HasColumnType("uuid");
        builder.Property(log => log.ActorName).HasMaxLength(200);
        builder.Property(log => log.ActorRole).HasMaxLength(50);
        builder.Property(log => log.Source).HasMaxLength(20).IsRequired();
        builder.Property(log => log.Module).HasMaxLength(50).IsRequired();
        builder.Property(log => log.Action).HasMaxLength(100).IsRequired();
        builder.Property(log => log.EntityType).HasMaxLength(50).IsRequired();
        builder.Property(log => log.EntityId).HasColumnType("uuid");
        builder.Property(log => log.Result).HasMaxLength(20).IsRequired();
        builder.Property(log => log.Changes).HasColumnType("jsonb");
        builder.Property(log => log.Reason).HasMaxLength(500);
        builder.Property(log => log.TraceId).HasMaxLength(100);
        builder.HasIndex(log => log.OccurredAt);
        builder.HasIndex(log => new { log.ActorUserId, log.OccurredAt });
        builder.HasIndex(log => new { log.EntityType, log.EntityId, log.OccurredAt });
    }
}
