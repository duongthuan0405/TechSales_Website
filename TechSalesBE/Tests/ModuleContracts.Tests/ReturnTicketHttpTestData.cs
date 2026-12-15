using AfterSaleModule.Domain.ValueObjects;
using InventoryModule.Domain.Enums;
using OrderingModule.Domain.Enums;
using OrderingModule.Infrastructure.Persistence;
using OrderingModule.Infrastructure.Persistence.Models;

namespace ModuleContracts.Tests;

internal sealed record ReturnTicketHttpData(Guid OrderId, Guid CustomerId, List<AfterSaleSerialKey> Keys)
{
    internal Dictionary<string, object?> Request()
    {
        return new Dictionary<string, object?>
        {
            ["reasonDescription"] = " Máy bị lỗi ", ["contactName"] = " Người đại diện ",
            ["contactPhone"] = " 0901234567 ", ["contactNote"] = " Gọi trước ",
            ["items"] = Keys.Select(key => new { key.ProductId, SerialNumber = " " + key.SerialNumber + " " }).ToList()
        };
    }

    internal static async Task<ReturnTicketHttpData> SeedAsync(AfterSaleLookupTestApp app, int count = 2,
        Guid? customerId = null, OrderStatus status = OrderStatus.DELIVERED)
    {
        Guid owner = customerId ?? Guid.NewGuid();
        Guid orderId = Guid.NewGuid();
        Guid productId = Guid.NewGuid();
        List<AfterSaleSerialKey> keys = Enumerable.Range(1, count)
            .Select(index => new AfterSaleSerialKey(productId, $"RETURN-{orderId:N}-{index}")).ToList();
        await app.WithDatabaseAsync<OrderingDbContext>(async db =>
        {
            db.Orders.Add(new OrderDbModel
            {
                Id = orderId, UserId = owner, Status = status, TotalProductAmount = 100000L * count,
                TotalAmount = 100000L * count, ShippingAddressSnapshot = "Địa chỉ lúc mua", CreatedAt = DateTimeOffset.UtcNow,
                Items = new List<OrderItemDbModel>
                {
                    new OrderItemDbModel
                    {
                        OrderId = orderId, ProductId = productId, Quantity = count, Price = 100000,
                        Units = keys.Select(key => new OrderItemUnitDbModel
                        {
                            OrderId = orderId, ProductId = key.ProductId, SerialNumber = key.SerialNumber
                        }).ToList()
                    }
                }
            });
            await db.SaveChangesAsync();
        });
        foreach (AfterSaleSerialKey key in keys)
        {
            await app.AddUnitAsync(key.ProductId, key.SerialNumber, ProductUnitStatus.SOLD);
        }
        return new ReturnTicketHttpData(orderId, owner, keys);
    }
}
