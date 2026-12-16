using InventoryModule.Infrastructure.Persistence.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
namespace InventoryModule.Infrastructure.Persistence.Configurations;
internal sealed class ReturnStockOperationConfiguration : IEntityTypeConfiguration<ReturnStockOperationDbModel>
{
    public void Configure(EntityTypeBuilder<ReturnStockOperationDbModel> builder)
    {
        builder.ToTable("ReturnStockOperation");
        builder.HasKey(row => row.OperationId);
        builder.Property(row => row.OperationId).ValueGeneratedNever();
        builder.Property(row => row.SerialNumber).HasMaxLength(Domain.Constants.ProductUnitConstants.MaxSerialNumberLength).IsRequired();
        builder.Property(row => row.TargetStatus).HasMaxLength(50).IsRequired();
        builder.Property(row => row.ProcessedAt).HasColumnType("timestamp with time zone");
    }
}
