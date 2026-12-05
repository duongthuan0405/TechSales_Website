using CommonModule.BusinessExceptions;
using OrderingModule.Application.UseCases.Orders.GetMyOrderById;
using OrderingModule.Application.UseCases.Orders.GetMyOrders;
using OrderingModule.Application.UseCases.Orders.GetOrderByIdForManagement;
using OrderingModule.Application.UseCases.Orders.GetOrdersForManagement;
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

    [Theory]
    [InlineData("PENDING")]
    [InlineData("APPROVED")]
    [InlineData("SHIPPING")]
    [InlineData("DELIVERED")]
    [InlineData("CANCELLED")]
    public async Task Management_receives_all_assigned_serials_in_every_state(string status)
    {
        List<string> serials = new List<string> { "SERIAL-A", "SERIAL-B" };
        Order order = OrderQueryRepositoryFake.Purchase(status, serials);
        OrderQueryRepositoryFake repository = new OrderQueryRepositoryFake { StoredOrder = order };
        GetOrderByIdForManagement_UCHandler handler = new GetOrderByIdForManagement_UCHandler(repository);

        GetOrderByIdForManagement_UCOutput result = await handler.Handle(
            new GetOrderByIdForManagement_UCInput(order.Id), default);

        Assert.Equal(serials, Assert.Single(result.Items).SerialNumbers);
        Assert.Equal(order.UserId, result.UserId);
    }

    [Fact]
    public async Task Unassigned_serials_are_empty_for_customer_and_management()
    {
        Order order = OrderQueryRepositoryFake.Purchase("SHIPPING");
        OrderQueryRepositoryFake repository = new OrderQueryRepositoryFake { StoredOrder = order };

        GetMyOrderById_UCOutput customer = await new GetMyOrderById_UCHandler(repository)
            .Handle(new GetMyOrderById_UCInput(order.UserId, order.Id), default);
        GetOrderByIdForManagement_UCOutput management = await new GetOrderByIdForManagement_UCHandler(repository)
            .Handle(new GetOrderByIdForManagement_UCInput(order.Id), default);

        Assert.Empty(Assert.Single(customer.Items).SerialNumbers);
        Assert.Empty(Assert.Single(management.Items).SerialNumbers);
    }

    [Fact]
    public async Task Missing_order_returns_not_found_for_both_detail_use_cases()
    {
        OrderQueryRepositoryFake repository = new OrderQueryRepositoryFake();
        BusinessException customer = await Assert.ThrowsAsync<BusinessException>(
            () => new GetMyOrderById_UCHandler(repository)
                .Handle(new GetMyOrderById_UCInput(Guid.NewGuid(), Guid.NewGuid()), default));
        BusinessException management = await Assert.ThrowsAsync<BusinessException>(
            () => new GetOrderByIdForManagement_UCHandler(repository)
                .Handle(new GetOrderByIdForManagement_UCInput(Guid.NewGuid()), default));

        Assert.Equal(BusinessExceptionCode.NOT_FOUND, customer.Code);
        Assert.Equal(BusinessExceptionCode.NOT_FOUND, management.Code);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("999")]
    [InlineData("")]
    [InlineData("UNKNOWN")]
    public void Numeric_or_unknown_statuses_are_rejected(string status)
    {
        GetMyOrders_UCInput input = new GetMyOrders_UCInput(Guid.NewGuid(), status);
        Assert.False(new GetMyOrders_UCInput_Validator().Validate(input).IsValid);
    }

    [Fact]
    public void Management_rejects_reversed_dates_and_pagination_overflow()
    {
        DateTimeOffset now = DateTimeOffset.UtcNow;
        GetOrdersForManagement_UCInput_Validator validator = new GetOrdersForManagement_UCInput_Validator();
        Assert.False(validator.Validate(new GetOrdersForManagement_UCInput(From: now, To: now.AddDays(-1))).IsValid);
        Assert.False(validator.Validate(new GetOrdersForManagement_UCInput(PageNumber: int.MaxValue, PageSize: 100)).IsValid);
        Assert.True(validator.Validate(new GetOrdersForManagement_UCInput(From: now, To: now, Status: "delivered")).IsValid);
    }
}
