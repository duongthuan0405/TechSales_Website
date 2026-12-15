using InventoryModule.Infrastructure.Persistence.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace InventoryModule.Infrastructure.Persistence.Configurations;

internal sealed class OrderReservationConfiguration : IEntityTypeConfiguration<OrderReservationDbModel>
{
    public void Configure(EntityTypeBuilder<OrderReservationDbModel> builder)
    {
        builder.ToTable("OrderReservation");
        builder.HasKey(row => new { row.OrderId, row.ProductId });
        builder.Property(row => row.OrderId).ValueGeneratedNever();
        builder.Property(row => row.ProductId).ValueGeneratedNever();
        builder.Property(row => row.State).HasMaxLength(20).IsRequired();
        builder.Property(row => row.SerialsJson).HasColumnType("text").IsRequired();
    }
}
