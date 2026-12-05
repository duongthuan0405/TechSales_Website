using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using OrderingModule.Domain.Enums;
using OrderingModule.Infrastructure.Persistence;
using OrderingModule.Infrastructure.Persistence.Models;
using OrderingModule.Infrastructure.Repositories;

namespace ModuleContracts.Tests;

internal sealed class OrderSqliteStore : IAsyncDisposable
{
    private readonly SqliteConnection _connection;

    public OrderingDbContext Db { get; }
    public OrderRepository Repository { get; }

    private OrderSqliteStore(SqliteConnection connection, OrderingDbContext db)
    {
        _connection = connection;
        Db = db;
        Repository = new OrderRepository(db);
    }

    public static async Task<OrderSqliteStore> CreateAsync()
    {
        SqliteConnection connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        DbContextOptions<OrderingDbContext> options = new DbContextOptionsBuilder<OrderingDbContext>()
            .UseSqlite(connection)
            .ReplaceService<IModelCustomizer, OrderSqliteModelCustomizer>()
            .Options;
        OrderingDbContext db = new OrderingDbContext(options);
        await db.Database.EnsureCreatedAsync();
        return new OrderSqliteStore(connection, db);
    }

    public async Task<Guid> AddOrderAsync(Guid customerId, OrderStatus status, DateTimeOffset createdAt,
        Guid? orderId = null, Guid? productId = null)
    {
        Guid id = orderId ?? Guid.NewGuid();
        OrderDbModel model = new OrderDbModel
        {
            Id = id,
            UserId = customerId,
            Status = status,
            TotalProductAmount = 200_000,
            ShippingFee = 20_000,
            DiscountAmount = 10_000,
            TotalAmount = 210_000,
            ShippingAddressSnapshot = "Nguyễn Văn A | 0901234567 | Địa chỉ lúc mua",
            CreatedAt = createdAt,
            Items = new List<OrderItemDbModel>
            {
                new OrderItemDbModel
                {
                    OrderId = id,
                    ProductId = productId ?? Guid.NewGuid(),
                    Price = 100_000,
                    Quantity = 2
                }
            }
        };
        Db.Orders.Add(model);
        await Db.SaveChangesAsync();
        Db.ChangeTracker.Clear();
        return id;
    }

    public async ValueTask DisposeAsync()
    {
        await Db.DisposeAsync();
        await _connection.DisposeAsync();
    }
}

// SQLite covers relational filtering, mapping and the partial unique index. PostgreSQL row locks
// and trigger behavior are checked separately; the fixture does not emulate those guarantees.
internal sealed class OrderSqliteModelCustomizer : ModelCustomizer
{
    public OrderSqliteModelCustomizer(ModelCustomizerDependencies dependencies) : base(dependencies)
    {
    }

    public override void Customize(ModelBuilder modelBuilder, DbContext context)
    {
        base.Customize(modelBuilder, context);
        modelBuilder.Entity<OrderDbModel>()
            .Property(order => order.CreatedAt)
            .HasConversion(value => value.UtcTicks, value => new DateTimeOffset(value, TimeSpan.Zero))
            .HasColumnType("INTEGER")
            .HasDefaultValueSql(null);
        modelBuilder.Entity<OrderDbModel>()
            .Property(order => order.UpdatedAt)
            .HasConversion(
                value => value.HasValue ? value.Value.UtcTicks : (long?)null,
                value => value.HasValue ? new DateTimeOffset(value.Value, TimeSpan.Zero) : (DateTimeOffset?)null)
            .HasColumnType("INTEGER");
    }
}
