using CommonModule.BusinessExceptions;
using CommonModule.Domain.Exceptions;
using MediatR;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OrderingModule.Application.Ports;
using OrderingModule.Application.Services;
using OrderingModule.Application.UseCases.Orders.PreviewCheckout;
using OrderingModule.Domain.Rules;
using OrderingModule.Domain.ValueObjects;
using TechSalesBE.WebAPI.Integration;
using Xunit;

namespace ModuleContracts.Tests;

public sealed class OrderingCheckoutTests
{
    [Fact]
    public async Task Preview_validation_runs_through_the_registered_pipeline()
    {
        ServiceCollection services = new ServiceCollection();
        services.AddLogging();
        IConfiguration configuration = new ConfigurationBuilder().AddInMemoryCollection(
            new Dictionary<string, string?> { ["ORDERING:DbConnectionString"] = "Host=unused;Database=unused" })
            .Build();
        OrderingModule.Presentation.ModuleRegistration.ModuleRegistration.RegisterModule(services, configuration);
        IntegrationRegistration.RegisterModule(services);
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
        Assert.Empty(fixture.Data.VoucherUses);
    }

    private static CheckoutVoucher ValidVoucher()
    {
        return new CheckoutVoucher(Guid.NewGuid(), true, TestClock.Now.AddDays(-1), TestClock.Now.AddDays(1),
            10, 0, "PERCENTAGE", 10, null, "PRODUCT");
    }

    private sealed class CheckoutFixture
    {
        public OrderingCheckoutMockData Data { get; } = new OrderingCheckoutMockData();
        public PreviewCheckout_UCHandler Preview { get; }

        public CheckoutFixture()
        {
            TestClock clock = new TestClock();
            OrderingPromotionsAdapter promotions = new OrderingPromotionsAdapter(Data);
            CheckoutPreparation preparation = new CheckoutPreparation(new OrderingProductsAdapter(Data),
                new OrderingShippingAdapter(Data), promotions, clock);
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

}
