using CommonModule.BusinessExceptions;
using CommonModule.Domain.Exceptions;
using Microsoft.Extensions.Logging.Abstractions;
using MediatR;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using OrderingModule.Application.Ports;
using OrderingModule.Application.Repositories;
using OrderingModule.Application.Services;
using OrderingModule.Application.UseCases.Orders.CreateOrder;
using OrderingModule.Application.UseCases.Orders.PreviewCheckout;
using OrderingModule.Domain.Entities;
using OrderingModule.Domain.Enums;
using OrderingModule.Domain.Rules;
using OrderingModule.Domain.ValueObjects;
using TechSalesBE.WebAPI.Integration;
using Xunit;

namespace ModuleContracts.Tests;

public sealed class OrderingCheckoutTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Create_initializes_payment_only_after_order_has_been_saved(bool online)
    {
        CheckoutFixture fixture = new CheckoutFixture();
        Guid methodId = online ? OrderingCheckoutMockData.OnlineMethodId : OrderingCheckoutMockData.CashMethodId;
        fixture.Data.BeforePaymentCreate = orderId => Assert.Equal(orderId, fixture.Repository.SavedOrder!.Id);
        CreateOrder_UCOutput output = await fixture.Create.Handle(Input(null) with { TransactionMethodId = methodId }, default);
        Assert.True(output.PaymentInitialized);
        Assert.NotNull(output.PaymentId);
        Assert.Null(output.PaymentWarning);
        Assert.Equal(fixture.Data.CreatedPaymentId, output.PaymentId);
        Assert.Equal(output.OrderId, fixture.Data.PaymentOrderId);
        Assert.Equal(OrderingCheckoutMockData.CustomerId, fixture.Data.PaymentCustomerId);
        Assert.Equal(methodId, fixture.Data.PaymentMethodId);
        Assert.Equal(methodId, output.TransactionMethodId);
        Assert.Equal(1, fixture.Data.PaymentCreateCalls);
    }

    [Fact]
    public async Task Unknown_payment_method_fails_before_order_stock_or_voucher_changes()
    {
        CheckoutFixture fixture = new CheckoutFixture();
        await Assert.ThrowsAsync<BusinessException>(() => fixture.Create.Handle(
            Input("SAVE10") with { TransactionMethodId = Guid.NewGuid() }, default));
        Assert.Null(fixture.Repository.SavedOrder);
        Assert.Equal(0, fixture.Data.ReserveCalls);
        Assert.Equal(0, fixture.Data.VoucherUseCalls);
        Assert.Equal(0, fixture.Data.PaymentCreateCalls);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Payment_failure_returns_committed_order_without_releasing_its_stock_or_voucher(bool cartAlsoFails)
    {
        CheckoutFixture fixture = new CheckoutFixture();
        fixture.Data.FailPaymentCreate = true;
        fixture.Data.FailCartUpdate = cartAlsoFails;
        CreateOrder_UCOutput output = await fixture.Create.Handle(Input("SAVE10"), default);
        Assert.Equal(output.OrderId, fixture.Repository.SavedOrder!.Id);
        Assert.False(output.PaymentInitialized);
        Assert.Null(output.PaymentId);
        Assert.False(string.IsNullOrWhiteSpace(output.PaymentWarning));
        Assert.Equal(!cartAlsoFails, output.CartUpdated);
        Assert.Equal(cartAlsoFails, output.Warning != null);
        Assert.Equal(0, fixture.Data.ReleaseCalls);
        Assert.Equal(0, fixture.Data.VoucherRestoreCalls);
        Assert.True(fixture.Data.Reservations.ContainsKey(output.OrderId));
        Assert.Equal(1, fixture.Data.PaymentCreateCalls);
    }

    [Fact]
    public async Task Save_failure_never_initializes_payment()
    {
        CheckoutFixture fixture = new CheckoutFixture();
        fixture.Repository.SaveError = new InvalidOperationException("Test save failure.");
        await Assert.ThrowsAsync<InvalidOperationException>(() => fixture.Create.Handle(Input(null), default));
        Assert.Equal(0, fixture.Data.PaymentCreateCalls);
    }

    [Fact]
    public async Task Preview_validation_runs_through_the_registered_pipeline()
    {
        ServiceCollection services = new ServiceCollection();
        services.AddLogging();
        IConfiguration configuration = new ConfigurationBuilder().AddInMemoryCollection(
            new Dictionary<string, string?> { ["ORDERING:DbConnectionString"] = "Host=unused;Database=unused" })
            .Build();
        OrderingModule.Presentation.ModuleRegistration.ModuleRegistration.RegisterModule(services, configuration);
        IHostEnvironment testEnvironment = Host.CreateApplicationBuilder(
            new HostApplicationBuilderSettings { EnvironmentName = "Testing" }).Environment;

        IntegrationRegistration.RegisterModule(services, testEnvironment);
        OrderingFixtureRegistration.Register(services);
        await using ServiceProvider provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
        await using AsyncServiceScope scope = provider.CreateAsyncScope();
        ISender sender = scope.ServiceProvider.GetRequiredService<ISender>();

        BusinessException error = await Assert.ThrowsAsync<BusinessException>(() => sender.Send(
            new PreviewCheckout_UCInput(Guid.Empty, new List<CheckoutRequestedItem>(), Guid.Empty, null)));

        Assert.Equal(BusinessExceptionCode.BAD_REQUEST, error.Code);
        Assert.Contains("CustomerId", error.Errors.Keys);
        Assert.Contains("AddressId", error.Errors.Keys);
        Assert.Contains("Items", error.Errors.Keys);
    }

    [Fact]
    public void Duplicate_products_are_normalized_and_quantity_overflow_is_rejected()
    {
        Guid productId = Guid.NewGuid();
        List<CheckoutRequestedItem> normalized = CheckoutRules.NormalizeItems(new List<CheckoutRequestedItem>
        {
            new CheckoutRequestedItem(productId, 2), new CheckoutRequestedItem(productId, 3)
        });
        Assert.Equal(5, Assert.Single(normalized).Quantity);
        Assert.Throws<DomainException>(() => CheckoutRules.NormalizeItems(new List<CheckoutRequestedItem>
        {
            new CheckoutRequestedItem(productId, int.MaxValue), new CheckoutRequestedItem(productId, 1)
        }));
    }

    [Fact]
    public void Product_multiplication_sum_and_shipping_addition_reject_overflow()
    {
        Assert.Throws<DomainException>(() => CheckoutRules.GetProductAmount(new List<CheckoutLine>
        {
            new CheckoutLine(Guid.NewGuid(), long.MaxValue, 2)
        }));
        Assert.Throws<DomainException>(() => CheckoutRules.GetProductAmount(new List<CheckoutLine>
        {
            new CheckoutLine(Guid.NewGuid(), long.MaxValue, 1), new CheckoutLine(Guid.NewGuid(), 1, 1)
        }));
        Assert.Throws<DomainException>(() => CheckoutRules.GetTotalAmount(long.MaxValue, 1, 0));
    }

    [Fact]
    public void Shipping_discount_cannot_discount_product_value_and_percentage_handles_large_values()
    {
        CheckoutVoucher voucher = ValidVoucher() with { Scope = "SHIPPING", DiscountKind = "FIXED", DiscountValue = 500_000 };
        Assert.Equal(30_000, CheckoutRules.GetDiscount(voucher, 100_000, 30_000, TestClock.Now));

        CheckoutVoucher percentage = ValidVoucher() with { DiscountValue = 100 };
        Assert.Equal(long.MaxValue, CheckoutRules.GetDiscount(percentage, long.MaxValue, 0, TestClock.Now));

        CheckoutVoucher capped = ValidVoucher() with { MaximumDiscountAmount = 5_000 };
        Assert.Equal(5_000, CheckoutRules.GetDiscount(capped, 100_000, 30_000, TestClock.Now));
    }

    [Theory]
    [InlineData("inactive")]
    [InlineData("future")]
    [InlineData("expired")]
    [InlineData("quota")]
    [InlineData("minimum")]
    [InlineData("scope")]
    [InlineData("percentage")]
    [InlineData("negative")]
    public void Invalid_voucher_conditions_are_rejected(string scenario)
    {
        CheckoutVoucher voucher = ValidVoucher();
        voucher = scenario switch
        {
            "inactive" => voucher with { IsActive = false },
            "future" => voucher with { StartsAt = TestClock.Now.AddDays(1) },
            "expired" => voucher with { EndsAt = TestClock.Now },
            "quota" => voucher with { RemainingUses = 0 },
            "minimum" => voucher with { MinimumProductAmount = 1_000_000 },
            "scope" => voucher with { Scope = "UNKNOWN" },
            "percentage" => voucher with { DiscountValue = 101 },
            "negative" => voucher with { MaximumDiscountAmount = -1 },
            _ => throw new ArgumentOutOfRangeException(nameof(scenario))
        };

        Assert.Throws<DomainException>(() => CheckoutRules.GetDiscount(voucher, 100_000, 30_000, TestClock.Now));
    }

    [Fact]
    public async Task Preview_computes_the_quote_without_any_side_effects()
    {
        CheckoutFixture fixture = new CheckoutFixture();
        PreviewCheckout_UCOutput output = await fixture.Preview.Handle(new PreviewCheckout_UCInput(
            OrderingCheckoutMockData.CustomerId, new List<CheckoutRequestedItem>
            {
                new CheckoutRequestedItem(OrderingCheckoutMockData.ProductId, 1),
                new CheckoutRequestedItem(OrderingCheckoutMockData.ProductId, 1)
            }, OrderingCheckoutMockData.AddressId, "SAVE10"), default);

        Assert.Equal(2, Assert.Single(output.Items).Quantity);
        Assert.Equal(200_000, output.TotalProductAmount);
        Assert.Equal(20_000, output.DiscountAmount);
        Assert.Equal(210_000, output.TotalAmount);
        Assert.Equal(0, fixture.Data.ReserveCalls);
        Assert.Equal(0, fixture.Data.VoucherUseCalls);
        Assert.Equal(0, fixture.Data.CartUpdateCalls);
        Assert.Null(fixture.Repository.SavedOrder);
        Assert.Empty(fixture.Data.Reservations);
        Assert.Empty(fixture.Data.VoucherUses);
    }

    [Fact]
    public async Task Create_reprices_after_preview_saves_snapshot_and_reduces_only_purchased_cart_quantity()
    {
        CheckoutFixture fixture = new CheckoutFixture();
        PreviewCheckout_UCOutput preview = await fixture.Preview.Handle(new PreviewCheckout_UCInput(
            OrderingCheckoutMockData.CustomerId, RequestedItems(), OrderingCheckoutMockData.AddressId, null), default);
        Assert.Equal(200_000, preview.TotalProductAmount);

        fixture.Data.Products[OrderingCheckoutMockData.ProductId] = new OrderingProduct(
            OrderingCheckoutMockData.ProductId, 150_000, "ACTIVE");
        CreateOrder_UCOutput result = await fixture.Create.Handle(Input(null), default);

        Assert.Equal("PENDING", result.Status);
        Assert.Equal(300_000, result.TotalProductAmount);
        Assert.Equal(150_000, Assert.Single(result.Items).Price);
        Assert.True(result.CartUpdated);
        Assert.Null(result.Warning);
        Order saved = Assert.IsType<Order>(fixture.Repository.SavedOrder);
        Assert.Equal(OrderingCheckoutMockData.CustomerId, saved.UserId);
        Assert.Equal(result.ShippingAddressSnapshot, saved.ShippingAddressSnapshot);
        Assert.Empty(Assert.Single(saved.Items).SerialNumbers);
        Assert.Equal(2, Assert.Single(fixture.Data.Reservations[result.OrderId]).Quantity);
        Assert.Equal(3, fixture.Data.CartQuantities[(OrderingCheckoutMockData.CustomerId, OrderingCheckoutMockData.ProductId)]);
        Assert.Equal(3, fixture.Data.CartQuantities[(OrderingCheckoutMockData.CustomerId, OrderingCheckoutMockData.SecondProductId)]);
        Assert.Equal(0, fixture.Data.VoucherUseCalls);

        fixture.Data.Products[OrderingCheckoutMockData.ProductId] = new OrderingProduct(
            OrderingCheckoutMockData.ProductId, 999_999, "ACTIVE");
        fixture.Data.Addresses[OrderingCheckoutMockData.AddressId] = new OrderingShippingQuote(
            OrderingCheckoutMockData.AddressId, OrderingCheckoutMockData.CustomerId, "Địa chỉ đã đổi", 99_999);
        Assert.Equal(150_000, Assert.Single(saved.Items).Price);
        Assert.Equal(result.ShippingAddressSnapshot, saved.ShippingAddressSnapshot);
        Assert.Equal(330_000, saved.TotalAmount);
    }

    [Theory]
    [InlineData("missing")]
    [InlineData("inactive")]
    [InlineData("unpriced")]
    [InlineData("address")]
    [InlineData("foreign-address")]
    public async Task Invalid_product_or_address_is_rejected_before_reservation(string scenario)
    {
        CheckoutFixture fixture = new CheckoutFixture();
        CreateOrder_UCInput input = Input(null);
        if (scenario == "missing")
        {
            input = input with { Items = new List<CheckoutRequestedItem> { new CheckoutRequestedItem(Guid.NewGuid(), 1) } };
        }
        else if (scenario == "inactive")
        {
            input = input with { Items = new List<CheckoutRequestedItem> { new CheckoutRequestedItem(OrderingCheckoutMockData.InactiveProductId, 1) } };
        }
        else if (scenario == "unpriced")
        {
            input = input with { Items = new List<CheckoutRequestedItem> { new CheckoutRequestedItem(OrderingCheckoutMockData.UnpricedProductId, 1) } };
        }
        else if (scenario == "address")
        {
            input = input with { AddressId = Guid.NewGuid() };
        }
        else
        {
            input = input with { AddressId = OrderingCheckoutMockData.ForeignAddressId };
        }

        Exception? error = await Record.ExceptionAsync(() => fixture.Create.Handle(input, default));
        Assert.NotNull(error);
        Assert.True(error is BusinessException || error is DomainException);
        Assert.Equal(0, fixture.Data.ReserveCalls);
        Assert.Equal(0, fixture.Data.CartUpdateCalls);
        Assert.Null(fixture.Repository.SavedOrder);
    }

    [Theory]
    [InlineData("reserve")]
    [InlineData("stock")]
    [InlineData("voucher")]
    [InlineData("save")]
    public async Task Failed_creation_preserves_cart_and_compensates_mock_side_effects(string failure)
    {
        CheckoutFixture fixture = new CheckoutFixture();
        if (failure == "reserve")
        {
            fixture.Data.FailInventoryReserve = true;
        }
        else if (failure == "stock")
        {
            fixture.Data.AvailableStock[OrderingCheckoutMockData.ProductId] = 1;
        }
        else if (failure == "voucher")
        {
            fixture.Data.FailVoucherUse = true;
        }
        else
        {
            fixture.Repository.SaveError = new InvalidOperationException("Simulated database save failure.");
        }

        int availableStockBefore = fixture.Data.AvailableStock[OrderingCheckoutMockData.ProductId];
        List<string> availableSerialsBefore =
            fixture.Data.AvailableSerialsByProduct[OrderingCheckoutMockData.ProductId].ToList();

        await Assert.ThrowsAnyAsync<Exception>(() => fixture.Create.Handle(Input("SAVE10"), default));

        Assert.Null(fixture.Repository.SavedOrder);
        Assert.Empty(fixture.Data.Reservations);
        Assert.Empty(fixture.Data.ReservedSerialsByOrder);
        Assert.Equal(availableStockBefore, fixture.Data.AvailableStock[OrderingCheckoutMockData.ProductId]);
        Assert.Equal(availableSerialsBefore,
            fixture.Data.AvailableSerialsByProduct[OrderingCheckoutMockData.ProductId]);
        Assert.Empty(fixture.Data.VoucherUses);
        Assert.Equal(20, fixture.Data.Vouchers["SAVE10"].RemainingUses);
        Assert.Equal(0, fixture.Data.CartUpdateCalls);
        Assert.Equal(5, fixture.Data.CartQuantities[(OrderingCheckoutMockData.CustomerId, OrderingCheckoutMockData.ProductId)]);
    }

    [Fact]
    public async Task Compensation_failures_do_not_replace_the_original_save_failure()
    {
        CheckoutFixture fixture = new CheckoutFixture();
        InvalidOperationException original = new InvalidOperationException("Original database failure.");
        fixture.Repository.SaveError = original;
        fixture.Data.FailVoucherRestore = true;
        fixture.Data.FailInventoryRelease = true;

        InvalidOperationException error = await Assert.ThrowsAsync<InvalidOperationException>(
            () => fixture.Create.Handle(Input("SAVE10"), default));

        Assert.Same(original, error);
        Assert.Equal(1, fixture.Data.VoucherRestoreCalls);
        Assert.Equal(1, fixture.Data.ReleaseCalls);
        Assert.Equal(0, fixture.Data.CartUpdateCalls);
    }

    [Fact]
    public async Task Cart_failure_returns_the_created_order_with_warning_and_does_not_release_its_resources()
    {
        CheckoutFixture fixture = new CheckoutFixture();
        fixture.Data.FailCartUpdate = true;

        CreateOrder_UCOutput result = await fixture.Create.Handle(Input("SAVE10"), default);

        Assert.Equal(fixture.Repository.SavedOrder!.Id, result.OrderId);
        Assert.False(result.CartUpdated);
        Assert.False(string.IsNullOrWhiteSpace(result.Warning));
        Assert.Contains("đã được tạo", result.Warning);
        Assert.Single(fixture.Data.Reservations);
        Assert.Single(fixture.Data.VoucherUses);
        Assert.Equal(0, fixture.Data.ReleaseCalls);
        Assert.Equal(0, fixture.Data.VoucherRestoreCalls);
        Assert.Equal(5, fixture.Data.CartQuantities[(OrderingCheckoutMockData.CustomerId, OrderingCheckoutMockData.ProductId)]);
    }

    [Fact]
    public async Task Promotion_restore_is_shared_with_cancellation_and_does_not_restore_twice()
    {
        CheckoutFixture fixture = new CheckoutFixture();
        CreateOrder_UCOutput result = await fixture.Create.Handle(Input("SAVE10"), default);
        MockOrderingPromotionsAdapter promotions = new MockOrderingPromotionsAdapter(fixture.Data);
        Assert.Equal(19, fixture.Data.Vouchers["SAVE10"].RemainingUses);

        await promotions.RestoreUsageAsync(result.OrderId, default);
        await promotions.RestoreUsageAsync(result.OrderId, default);

        Assert.Equal(20, fixture.Data.Vouchers["SAVE10"].RemainingUses);
        Assert.Empty(fixture.Data.VoucherUses);
    }

    [Fact]
    public async Task Empty_and_nonpositive_inputs_fail_their_use_case_validators()
    {
        CreateOrder_UCInput_Validator createValidator = new CreateOrder_UCInput_Validator();
        PreviewCheckout_UCInput_Validator previewValidator = new PreviewCheckout_UCInput_Validator();
        Assert.False((await createValidator.ValidateAsync(Input(null) with { TransactionMethodId = Guid.Empty })).IsValid);
        Assert.False((await createValidator.ValidateAsync(Input(null) with { Items = null })).IsValid);
        Assert.False((await createValidator.ValidateAsync(Input(null) with
        {
            Items = new List<CheckoutRequestedItem> { new CheckoutRequestedItem(OrderingCheckoutMockData.ProductId, 0) }
        })).IsValid);
        Assert.False((await previewValidator.ValidateAsync(new PreviewCheckout_UCInput(Guid.Empty,
            new List<CheckoutRequestedItem>(), Guid.Empty, null))).IsValid);
    }

    private static CheckoutVoucher ValidVoucher()
    {
        return new CheckoutVoucher(Guid.NewGuid(), true, TestClock.Now.AddDays(-1), TestClock.Now.AddDays(1),
            10, 0, "PERCENTAGE", 10, null, "PRODUCT");
    }

    private static List<CheckoutRequestedItem> RequestedItems()
    {
        return new List<CheckoutRequestedItem> { new CheckoutRequestedItem(OrderingCheckoutMockData.ProductId, 2) };
    }

    private static CreateOrder_UCInput Input(string? voucherCode)
    {
        return new CreateOrder_UCInput(OrderingCheckoutMockData.CustomerId, RequestedItems(),
            OrderingCheckoutMockData.AddressId, voucherCode, OrderingCheckoutMockData.CashMethodId);
    }

    private sealed class CheckoutFixture
    {
        public OrderingCheckoutMockData Data { get; } = new OrderingCheckoutMockData();
        public TestOrderRepository Repository { get; } = new TestOrderRepository();
        public CreateOrder_UCHandler Create { get; }
        public PreviewCheckout_UCHandler Preview { get; }

        public CheckoutFixture()
        {
            TestClock clock = new TestClock();
            MockOrderingPromotionsAdapter promotions = new MockOrderingPromotionsAdapter(Data);
            CheckoutPreparation preparation = new CheckoutPreparation(new MockOrderingProductsAdapter(Data),
                new MockOrderingShippingAdapter(Data), promotions, clock);
            Create = new CreateOrder_UCHandler(preparation, Repository, new MockOrderingInventoryAdapter(Data),
                promotions, new MockOrderingCartAdapter(Data), new DirectTransaction(), clock,
                NullLogger<CreateOrder_UCHandler>.Instance, new MockOrderingPaymentCreationAdapter(Data));
            Preview = new PreviewCheckout_UCHandler(preparation);
        }
    }

    private sealed class TestClock : TimeProvider
    {
        public static readonly DateTimeOffset Now = new DateTimeOffset(2026, 12, 2, 0, 0, 0, TimeSpan.Zero);

        public override DateTimeOffset GetUtcNow()
        {
            return Now;
        }
    }

    private sealed class DirectTransaction : IExecuteAtomically
    {
        public Task<T> ExecuteAtomicallyAsync<T>(Func<Task<T>> action, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return action();
        }
    }

    private sealed class TestOrderRepository : IOrderRepository
    {
        private Order? _pending;
        public Order? SavedOrder { get; private set; }
        public Exception? SaveError { get; set; }

        public Task AddAsync(Order order, CancellationToken cancellationToken)
        {
            _pending = order;
            return Task.CompletedTask;
        }

        public Task SaveChangesAsync(CancellationToken cancellationToken)
        {
            if (SaveError != null)
            {
                throw SaveError;
            }

            SavedOrder = _pending;
            return Task.CompletedTask;
        }

        public Task<Order?> GetByIdAsync(Guid orderId, CancellationToken cancellationToken)
        {
            return Task.FromResult(SavedOrder);
        }

        public Task<Order?> GetByIdForUpdateAsync(Guid orderId, CancellationToken cancellationToken)
        {
            return Task.FromResult(SavedOrder);
        }

        public Task<List<OrderItem>> GetItemsByOrderIdAsync(Guid orderId, CancellationToken cancellationToken)
        {
            return Task.FromResult(SavedOrder?.Items ?? new List<OrderItem>());
        }

        public Task<OrderPage> GetPageAsync(OrderQueryFilter filter, CancellationToken cancellationToken)
        {
            throw new NotSupportedException();
        }

        public Task AddOrderItemUnitsAsync(List<OrderItemUnit> units, CancellationToken cancellationToken)
        {
            throw new NotSupportedException();
        }

        public Task UpdateAsync(Order order, CancellationToken cancellationToken)
        {
            throw new NotSupportedException();
        }
    }
}
