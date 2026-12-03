using CommonModule.BusinessExceptions;
using OrderingModule.Application.UseCases.Orders.GetMyOrderById;
using OrderingModule.Application.UseCases.Orders.GetMyOrders;
using OrderingModule.Domain.Entities;
using Xunit;

namespace ModuleContracts.Tests;

public sealed class OrderQueryTests
{
    [Theory]
    [InlineData("PENDING", false)]
    [InlineData("APPROVED", false)]
    [InlineData("SHIPPING", true)]
    [InlineData("DELIVERED", true)]
    [InlineData("CANCELLED", false)]
    public async Task Customer_serial_visibility_is_enforced_in_the_use_case(string status, bool serialsVisible)
    {
        List<string> serials = new List<string> { "SERIAL-A", "SERIAL-B" };
        Order order = OrderQueryRepositoryFake.Purchase(status, serials);
        OrderQueryRepositoryFake repository = new OrderQueryRepositoryFake { StoredOrder = order };
        GetMyOrderById_UCHandler handler = new GetMyOrderById_UCHandler(repository);

        GetMyOrderById_UCOutput result = await handler.Handle(new GetMyOrderById_UCInput(order.UserId, order.Id), default);

        GetMyOrderById_Item item = Assert.Single(result.Items);
        if (serialsVisible)
        {
            Assert.Equal(serials, item.SerialNumbers);
        }
        else
        {
            Assert.Empty(item.SerialNumbers);
        }

        Assert.Equal(serials, Assert.Single(order.Items).SerialNumbers);
        Assert.Equal("Địa chỉ tại thời điểm mua hàng", result.ShippingAddressSnapshot);
        Assert.Equal(200_000, item.Price);
        Assert.Equal(2, item.Quantity);
        Assert.Equal(400_000, result.TotalProductAmount);
        Assert.Equal(30_000, result.ShippingFee);
        Assert.Equal(10_000, result.DiscountAmount);
        Assert.Equal(420_000, result.TotalAmount);
    }

    [Theory]
    [InlineData("PENDING")]
    [InlineData("APPROVED")]
    [InlineData("SHIPPING")]
    [InlineData("DELIVERED")]
    [InlineData("CANCELLED")]
    public async Task Another_customer_cannot_obtain_order_detail_or_serials(string status)
    {
        Order order = OrderQueryRepositoryFake.Purchase(status, new List<string> { "SECRET-SERIAL" });
        OrderQueryRepositoryFake repository = new OrderQueryRepositoryFake { StoredOrder = order };
        GetMyOrderById_UCHandler handler = new GetMyOrderById_UCHandler(repository);

        BusinessException error = await Assert.ThrowsAsync<BusinessException>(
            () => handler.Handle(new GetMyOrderById_UCInput(Guid.NewGuid(), order.Id), default));

        Assert.Equal(BusinessExceptionCode.FORBIDDEN, error.Code);
    }
}
