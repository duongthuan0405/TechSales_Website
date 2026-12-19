using AfterSaleModule.Infrastructure.Persistence;
using AfterSaleModule.Infrastructure.Persistence.Models;
using AfterSaleModule.Domain.Enums;
using AfterSaleModule.Application.Services;
using PaymentRefundModule.Infrastructure.Persistence;
using PaymentRefundModule.Infrastructure.Services;
using PaymentRefundModule.Contracts;
using System.Net.Http.Json;
using InventoryModule.Domain.Enums;
using InventoryModule.Infrastructure.Persistence;
using InventoryModule.Infrastructure.Persistence.Models;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using OrderingModule.Domain.Enums;
using OrderingModule.Infrastructure.Persistence;
using OrderingModule.Infrastructure.Persistence.Models;
using TechSalesBE.WebAPI.Integration;
using CommonModule.Presentation.Middlewares;
using AfterSaleRegistration = AfterSaleModule.Presentation.ModuleRegistration.ModuleRegistration;
using InventoryRegistration = InventoryModule.Presentation.ModuleRegistration.ModuleRegistration;
using OrderingRegistration = OrderingModule.Presentation.ModuleRegistration.ModuleRegistration;

namespace ModuleContracts.Tests;

internal sealed class AfterSaleLookupTestApp : IAsyncDisposable
{
    private readonly WebApplication _app;
    private readonly List<SqliteConnection> _connections;
    private readonly HttpClient _client;
    internal OrderingSaveFailureInterceptor WriteGuard { get; }
    internal AfterSaleSaveFailureInterceptor SaveFailure { get; }

    private AfterSaleLookupTestApp(WebApplication app, List<SqliteConnection> connections,
        OrderingSaveFailureInterceptor writeGuard, AfterSaleSaveFailureInterceptor saveFailure)
    {
        _app = app;
        _connections = connections;
        _client = app.GetTestClient();
        WriteGuard = writeGuard;
        SaveFailure = saveFailure;
    }

    internal static async Task<AfterSaleLookupTestApp> CreateAsync(Action<IServiceCollection>? configure = null)
    {
        List<SqliteConnection> connections = new List<SqliteConnection>();
        for (int index = 0; index < 4; index++)
        {
            SqliteConnection connection = new SqliteConnection("Data Source=:memory:");
            await connection.OpenAsync();
            connections.Add(connection);
        }
        WebApplicationBuilder builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Testing" });
        builder.WebHost.UseTestServer();
        builder.Logging.ClearProviders();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["AFTERSALE:DbConnectionString"] = "Host=unused;Database=unused",
            ["ORDERING:DbConnectionString"] = "Host=unused;Database=unused",
            ["INVENTORY:DbConnectionString"] = "Host=unused;Database=unused"
        });
        AfterSaleRegistration.RegisterModule(builder.Services, builder.Configuration);
        OrderingRegistration.RegisterModule(builder.Services, builder.Configuration);
        InventoryRegistration.RegisterModule(builder.Services, builder.Configuration);
        IntegrationRegistration.RegisterModule(builder.Services, builder.Environment);
        builder.Services.AddDbContext<PaymentRefundDbContext>(options => options.UseSqlite(connections[3]));
        builder.Services.AddScoped<IAfterSalePaymentStatusQuery, AfterSalePaymentStatusQuery>();
        OrderingSaveFailureInterceptor writeGuard = new OrderingSaveFailureInterceptor();
        AfterSaleSaveFailureInterceptor saveFailure = new AfterSaleSaveFailureInterceptor();
        ReplaceDatabase<OrderingDbContext>(builder.Services, connections[0], writeGuard, convertOrderingTimes: true);
        ReplaceDatabase<InventoryDbContext>(builder.Services, connections[1], writeGuard);
        ReplaceDatabase<AfterSaleDbContext>(builder.Services, connections[2], writeGuard);
        builder.Services.AddDbContext<AfterSaleDbContext>(options => options.AddInterceptors(saveFailure));
        builder.Services.AddSingleton<AfterSaleSqliteWriteGate>();
        builder.Services.AddScoped<IAfterSaleIntakeTransaction, SqliteAfterSaleIntakeTransaction>();
        builder.Services.AddScoped<IAfterSaleTicketTransaction, SqliteAfterSaleTicketTransaction>();
        builder.Services.AddTransient<GlobalExceptionMiddleware>();
        builder.Services.AddAuthentication("AfterSaleTest")
            .AddScheme<AuthenticationSchemeOptions, OrderingTestAuthenticationHandler>("AfterSaleTest", options => { });
        builder.Services.AddAuthorization();
        configure?.Invoke(builder.Services);
        WebApplication app = builder.Build();
        app.UseMiddleware<GlobalExceptionMiddleware>();
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapControllers();
        await app.StartAsync();
        await using (AsyncServiceScope scope = app.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<OrderingDbContext>().Database.EnsureCreatedAsync();
            await scope.ServiceProvider.GetRequiredService<InventoryDbContext>().Database.EnsureCreatedAsync();
            await scope.ServiceProvider.GetRequiredService<AfterSaleDbContext>().Database.EnsureCreatedAsync();
            await scope.ServiceProvider.GetRequiredService<PaymentRefundDbContext>().Database.EnsureCreatedAsync();
        }
        return new AfterSaleLookupTestApp(app, connections, writeGuard, saveFailure);
    }

    private static void ReplaceDatabase<TContext>(IServiceCollection services, SqliteConnection connection,
        OrderingSaveFailureInterceptor writeGuard, bool convertOrderingTimes = false) where TContext : DbContext
    {
        services.RemoveAll<DbContextOptions<TContext>>();
        services.RemoveAll<IDbContextOptionsConfiguration<TContext>>();
        services.AddDbContext<TContext>(options =>
        {
            options.UseSqlite(connection);
            options.AddInterceptors(writeGuard);
            if (convertOrderingTimes)
            {
                options.ReplaceService<IModelCustomizer, OrderSqliteModelCustomizer>();
            }
            if (typeof(TContext) == typeof(AfterSaleDbContext))
            {
                options.ReplaceService<IModelCustomizer, AfterSaleSqliteModelCustomizer>();
            }
        });
    }

    internal async Task WithDatabaseAsync<TContext>(Func<TContext, Task> action) where TContext : DbContext
    {
        await using AsyncServiceScope scope = _app.Services.CreateAsyncScope();
        await action(scope.ServiceProvider.GetRequiredService<TContext>());
    }

    internal async Task<T> WithServiceAsync<TService, T>(Func<TService, Task<T>> action) where TService : notnull
    {
        await using AsyncServiceScope scope = _app.Services.CreateAsyncScope();
        return await action(scope.ServiceProvider.GetRequiredService<TService>());
    }

    internal async Task<HttpResponseMessage> GetAsync(string query, string? role = "Staff", Guid? actor = null)
    {
        return await SendAsync(HttpMethod.Get, "/api/after-sale/serials/lookup?" + query, role: role, actor: actor);
    }

    internal async Task<HttpResponseMessage> SendAsync(HttpMethod method, string path, object? body = null,
        string? role = "Staff", Guid? actor = null)
    {
        using HttpRequestMessage request = new HttpRequestMessage(method, path);
        if (role != null)
        {
            request.Headers.Add("X-Test-Actor", (actor ?? Guid.NewGuid()).ToString());
            request.Headers.Add("X-Test-Role", role);
        }
        if (body != null)
        {
            request.Content = JsonContent.Create(body);
        }
        return await _client.SendAsync(request);
    }

    internal async Task<Guid> AddSaleAsync(Guid productId, string serial, OrderStatus status = OrderStatus.DELIVERED,
        Guid? customerId = null, DateTimeOffset? orderedAt = null, bool active = true)
    {
        Guid id = Guid.NewGuid();
        await WithDatabaseAsync<OrderingDbContext>(async db =>
        {
            db.Orders.Add(new OrderDbModel
            {
                Id = id, UserId = customerId ?? Guid.NewGuid(), Status = status,
                TotalProductAmount = 100000, TotalAmount = 100000, ShippingAddressSnapshot = "Địa chỉ lúc mua",
                CreatedAt = orderedAt ?? DateTimeOffset.UtcNow,
                Items = new List<OrderItemDbModel>
                {
                    new OrderItemDbModel
                    {
                        OrderId = id, ProductId = productId, Price = 100000, Quantity = 1,
                        Units = new List<OrderItemUnitDbModel>
                        {
                            new OrderItemUnitDbModel { OrderId = id, ProductId = productId, SerialNumber = serial, IsActive = active }
                        }
                    }
                }
            });
            await db.SaveChangesAsync();
        });
        return id;
    }

    internal Task AddUnitAsync(Guid productId, string serial, ProductUnitStatus status = ProductUnitStatus.SOLD)
    {
        return WithDatabaseAsync<InventoryDbContext>(async db =>
        {
            db.ProductUnits.Add(new ProductUnitDbModel { ProductId = productId, SerialNumber = serial, Status = status });
            await db.SaveChangesAsync();
        });
    }

    internal async Task<Guid> AddReturnAsync(Guid orderId, Guid productId, string serial,
        ReturnItemDecision decision, bool processed = false, bool handedBack = false)
    {
        Guid id = Guid.NewGuid();
        await WithDatabaseAsync<AfterSaleDbContext>(async db =>
        {
            db.ReturnTickets.Add(new ReturnTicketDbModel
            {
                Id = id, OrderId = orderId, CustomerId = Guid.NewGuid(), CreatedBy = Guid.NewGuid(),
                ContactName = "Người mang hàng", ContactPhone = "0901234567", ReasonDescription = "Hàng lỗi",
                CreatedAt = DateTimeOffset.UtcNow, UpdatedAt = DateTimeOffset.UtcNow,
                Status = decision == ReturnItemDecision.PENDING ? ReturnTicketStatus.CHECKING : ReturnTicketStatus.PROCESSING,
                Items = new List<ReturnTicketItemDbModel>
                {
                    new ReturnTicketItemDbModel
                    {
                        Id = Guid.NewGuid(), ReturnTicketId = id, ProductId = productId, SerialNumber = serial,
                        Decision = decision, RefundAmount = decision == ReturnItemDecision.PENDING ? null : 0,
                        StockDisposition = decision == ReturnItemDecision.ACCEPTED ? ReturnStockDisposition.IN_STOCK : null,
                        InventoryProcessedAt = processed ? DateTimeOffset.UtcNow : null,
                        ReturnedToCustomerAt = handedBack ? DateTimeOffset.UtcNow : null
                    }
                }
            });
            await db.SaveChangesAsync();
        });
        return id;
    }

    internal async Task<Guid> AddRepairAsync(Guid orderId, Guid productId, string serial,
        RepairTicketItemStatus status, bool delivered)
    {
        Guid id = Guid.NewGuid();
        await WithDatabaseAsync<AfterSaleDbContext>(async db =>
        {
            db.RepairTickets.Add(new RepairTicketDbModel
            {
                Id = id, CustomerId = Guid.NewGuid(), CreatedBy = Guid.NewGuid(), ContactName = "Người gửi máy",
                ContactPhone = "0901234567", CreatedAt = DateTimeOffset.UtcNow, UpdatedAt = DateTimeOffset.UtcNow,
                Items = new List<RepairTicketItemDbModel>
                {
                    new RepairTicketItemDbModel
                    {
                        Id = Guid.NewGuid(), RepairTicketId = id, OrderId = orderId, ProductId = productId,
                        SerialNumber = serial, Status = status, ProblemDescription = "Lỗi máy", ReceivedCondition = "Đã nhận máy",
                        UpdatedAt = DateTimeOffset.UtcNow, DeliveredToCustomerAt = delivered ? DateTimeOffset.UtcNow : null
                    }
                }
            });
            await db.SaveChangesAsync();
        });
        return id;
    }

    public async ValueTask DisposeAsync()
    {
        _client.Dispose();
        await _app.DisposeAsync();
        foreach (SqliteConnection connection in _connections)
        {
            await connection.DisposeAsync();
        }
    }
}
