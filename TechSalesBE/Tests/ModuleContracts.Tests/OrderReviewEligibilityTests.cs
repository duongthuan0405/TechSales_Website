using CommonModule.BusinessExceptions;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using OrderingModule.Contracts;
using OrderingModule.Infrastructure.Persistence;
using Xunit;
using OrderingRegistration = OrderingModule.Presentation.ModuleRegistration.ModuleRegistration;

namespace ModuleContracts.Tests;

public sealed class OrderReviewEligibilityTests
{
    [Fact]
    public async Task Delivered_purchase_of_the_requested_product_allows_review()
    {
        await using TestStore store = await TestStore.CreateAsync();
        Guid customerId = Guid.NewGuid();
        Guid productId = Guid.NewGuid();
        await store.AddPurchaseAsync(customerId, productId, "DELIVERED");

        OrderReviewEligibilityResult result = await store.Contract.CheckAsync(customerId, productId);

        Assert.Equal(OrderReviewEligibilityStatus.Eligible, result.Status);
        Assert.True(result.IsEligible);
        Assert.Empty(store.DbContext.ChangeTracker.Entries());
    }

    [Theory]
    [InlineData("PENDING")]
    [InlineData("APPROVED")]
    [InlineData("SHIPPING")]
    [InlineData("CANCELLED")]
    public async Task Purchase_without_delivery_does_not_allow_review(string status)
    {
        await using TestStore store = await TestStore.CreateAsync();
        Guid customerId = Guid.NewGuid();
        Guid productId = Guid.NewGuid();
        await store.AddPurchaseAsync(customerId, productId, status);

        OrderReviewEligibilityResult result = await store.Contract.CheckAsync(customerId, productId);

        Assert.Equal(OrderReviewEligibilityStatus.NotDelivered, result.Status);
        Assert.False(result.IsEligible);
    }

    [Fact]
    public async Task No_purchase_is_distinguished_from_an_undelivered_purchase()
    {
        await using TestStore store = await TestStore.CreateAsync();

        OrderReviewEligibilityResult result = await store.Contract.CheckAsync(Guid.NewGuid(), Guid.NewGuid());

        Assert.Equal(OrderReviewEligibilityStatus.NoMatchingOrder, result.Status);
        Assert.False(result.IsEligible);
    }

    [Fact]
    public async Task Another_customers_delivered_order_does_not_establish_ownership_or_delivery()
    {
        await using TestStore store = await TestStore.CreateAsync();
        Guid customerId = Guid.NewGuid();
        Guid productId = Guid.NewGuid();
        await store.AddPurchaseAsync(Guid.NewGuid(), productId, "DELIVERED");

        OrderReviewEligibilityResult noPurchase = await store.Contract.CheckAsync(customerId, productId);
        Assert.Equal(OrderReviewEligibilityStatus.NoMatchingOrder, noPurchase.Status);
        Assert.False(noPurchase.IsEligible);

        await store.AddPurchaseAsync(customerId, productId, "PENDING");

        OrderReviewEligibilityResult pending = await store.Contract.CheckAsync(customerId, productId);
        Assert.Equal(OrderReviewEligibilityStatus.NotDelivered, pending.Status);
        Assert.False(pending.IsEligible);
    }

    [Fact]
    public async Task Delivery_of_a_different_product_does_not_allow_review()
    {
        await using TestStore store = await TestStore.CreateAsync();
        Guid customerId = Guid.NewGuid();
        Guid requestedProductId = Guid.NewGuid();
        await store.AddPurchaseAsync(customerId, Guid.NewGuid(), "DELIVERED");

        OrderReviewEligibilityResult noPurchase = await store.Contract.CheckAsync(customerId, requestedProductId);
        Assert.Equal(OrderReviewEligibilityStatus.NoMatchingOrder, noPurchase.Status);

        await store.AddPurchaseAsync(customerId, requestedProductId, "SHIPPING");

        OrderReviewEligibilityResult shipping = await store.Contract.CheckAsync(customerId, requestedProductId);
        Assert.Equal(OrderReviewEligibilityStatus.NotDelivered, shipping.Status);
        Assert.False(shipping.IsEligible);
    }

    [Fact]
    public async Task Any_delivered_purchase_qualifies_even_when_other_purchases_are_cancelled_or_pending()
    {
        await using TestStore store = await TestStore.CreateAsync();
        Guid customerId = Guid.NewGuid();
        Guid productId = Guid.NewGuid();
        await store.AddPurchaseAsync(customerId, productId, "PENDING");
        await store.AddPurchaseAsync(customerId, productId, "DELIVERED");
        await store.AddPurchaseAsync(customerId, productId, "CANCELLED");
        await store.AddPurchaseAsync(customerId, productId, "DELIVERED");

        OrderReviewEligibilityResult result = await store.Contract.CheckAsync(customerId, productId);

        Assert.True(result.IsEligible);
    }

    [Fact]
    public async Task Repeated_checks_read_the_current_order_status()
    {
        await using TestStore store = await TestStore.CreateAsync();
        Guid customerId = Guid.NewGuid();
        Guid productId = Guid.NewGuid();
        await store.AddPurchaseAsync(customerId, productId, "SHIPPING");
        Assert.False((await store.Contract.CheckAsync(customerId, productId)).IsEligible);

        await store.DbContext.Database.ExecuteSqlInterpolatedAsync($"""
            UPDATE "Order" SET "Status" = 'DELIVERED' WHERE "UserId" = {customerId}
            """);

        Assert.True((await store.Contract.CheckAsync(customerId, productId)).IsEligible);
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public async Task Invalid_ids_are_rejected_by_the_registered_validation_pipeline_before_querying(
        bool invalidCustomer, bool invalidProduct)
    {
        await using TestStore store = await TestStore.CreateAsync();
        Guid customerId = Guid.NewGuid();
        Guid productId = Guid.NewGuid();
        if (invalidCustomer)
        {
            customerId = Guid.Empty;
        }

        if (invalidProduct)
        {
            productId = Guid.Empty;
        }

        // Thiếu bảng sẽ gây lỗi SQL nếu validation không chặn trước handler.
        await store.DbContext.Database.ExecuteSqlRawAsync("DROP TABLE \"OrderItem\"");

        BusinessException error = await Assert.ThrowsAsync<BusinessException>(
            () => store.Contract.CheckAsync(customerId, productId));

        Assert.Equal(BusinessExceptionCode.BAD_REQUEST, error.Code);
        Assert.Equal(invalidCustomer, error.Errors.ContainsKey("CustomerId"));
        Assert.Equal(invalidProduct, error.Errors.ContainsKey("ProductId"));
        if (invalidCustomer)
        {
            Assert.Equal("Mã khách hàng không hợp lệ.", Assert.Single(error.Errors["CustomerId"]));
        }

        if (invalidProduct)
        {
            Assert.Equal("Mã sản phẩm không hợp lệ.", Assert.Single(error.Errors["ProductId"]));
        }
    }

    [Fact]
    public async Task Database_failure_is_not_reported_as_ineligibility()
    {
        await using TestStore store = await TestStore.CreateAsync();
        await store.DbContext.Database.ExecuteSqlRawAsync("DROP TABLE \"OrderItem\"");

        await Assert.ThrowsAsync<SqliteException>(
            () => store.Contract.CheckAsync(Guid.NewGuid(), Guid.NewGuid()));
    }

    [Fact]
    public async Task Cancellation_is_propagated_instead_of_returning_ineligibility()
    {
        await using TestStore store = await TestStore.CreateAsync();
        using CancellationTokenSource cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => store.Contract.CheckAsync(Guid.NewGuid(), Guid.NewGuid(), cancellation.Token));
    }

    private sealed class TestStore : IAsyncDisposable
    {
        private readonly SqliteConnection _connection;
        private readonly ServiceProvider _provider;
        private readonly AsyncServiceScope _scope;

        public OrderingDbContext DbContext { get; }
        public IOrderReviewEligibility Contract { get; }

        private TestStore(SqliteConnection connection, ServiceProvider provider, AsyncServiceScope scope)
        {
            _connection = connection;
            _provider = provider;
            _scope = scope;
            DbContext = scope.ServiceProvider.GetRequiredService<OrderingDbContext>();
            Contract = scope.ServiceProvider.GetRequiredService<IOrderReviewEligibility>();
        }

        public static async Task<TestStore> CreateAsync()
        {
            SqliteConnection connection = new SqliteConnection("Data Source=:memory:");
            await connection.OpenAsync();
            ServiceCollection services = new ServiceCollection();
            services.AddLogging();
            IConfiguration configuration = new ConfigurationBuilder().AddInMemoryCollection(
                new Dictionary<string, string?> { ["ORDERING:DbConnectionString"] = "Host=unused;Database=unused" })
                .Build();
            OrderingRegistration.RegisterModule(services, configuration);
            services.RemoveAll<DbContextOptions<OrderingDbContext>>();
            services.RemoveAll<IDbContextOptionsConfiguration<OrderingDbContext>>();
            services.AddDbContext<OrderingDbContext>(options => options.UseSqlite(connection));
            ServiceProvider provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
            AsyncServiceScope scope = provider.CreateAsyncScope();
            TestStore store = new TestStore(connection, provider, scope);

            // Chỉ tạo cột cần đọc; không có bảng serial để bảo vệ phạm vi truy vấn contract.
            await store.DbContext.Database.ExecuteSqlRawAsync("""
                CREATE TABLE "Order" ("Id" TEXT PRIMARY KEY, "UserId" TEXT NOT NULL, "Status" TEXT NOT NULL);
                CREATE TABLE "OrderItem" ("OrderId" TEXT NOT NULL, "ProductId" TEXT NOT NULL,
                    PRIMARY KEY ("OrderId", "ProductId"), FOREIGN KEY ("OrderId") REFERENCES "Order" ("Id"));
                """);
            return store;
        }

        public async Task AddPurchaseAsync(Guid customerId, Guid productId, string status)
        {
            Guid orderId = Guid.NewGuid();
            await DbContext.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO "Order" ("Id", "UserId", "Status") VALUES ({orderId}, {customerId}, {status});
                INSERT INTO "OrderItem" ("OrderId", "ProductId") VALUES ({orderId}, {productId});
                """);
        }

        public async ValueTask DisposeAsync()
        {
            await _scope.DisposeAsync();
            await _provider.DisposeAsync();
            await _connection.DisposeAsync();
        }
    }
}
