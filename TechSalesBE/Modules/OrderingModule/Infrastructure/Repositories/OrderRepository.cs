using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using OrderingModule.Application.Repositories;
using OrderingModule.Domain.Entities;
using OrderingModule.Domain.Rules;
using OrderingModule.Infrastructure.Persistence;
using OrderingModule.Infrastructure.Persistence.Models;

namespace OrderingModule.Infrastructure.Repositories;

internal sealed class OrderRepository : IOrderRepository
{
    private readonly OrderingDbContext _dbContext;
    private readonly Dictionary<Guid, Guid> _lockedOrders = new Dictionary<Guid, Guid>();

    public OrderRepository(OrderingDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<Order?> GetByIdAsync(Guid orderId, CancellationToken cancellationToken)
    {
        OrderDbModel? model = await _dbContext.Orders
            .AsNoTracking()
            .SingleOrDefaultAsync(order => order.Id == orderId, cancellationToken);
        if (model == null)
        {
            return null;
        }

        List<OrderItem> items = await GetItemsByOrderIdAsync(orderId, cancellationToken);
        return MapToDomain(model, items);
    }

    public async Task<Order?> GetByIdForUpdateAsync(Guid orderId, CancellationToken cancellationToken)
    {
        IDbContextTransaction transaction = RequireTransaction();
        if (!_dbContext.Database.IsNpgsql())
        {
            throw new NotSupportedException("Order row locking requires PostgreSQL.");
        }

        // Materialize the locked row before reading children so competing operations see the committed state.
        List<OrderDbModel> models = await _dbContext.Orders
            .FromSqlInterpolated($"""
                SELECT * FROM ordering."Order" WHERE "Id" = {orderId} FOR UPDATE
                """)
            .AsNoTracking()
            .ToListAsync(cancellationToken);
        OrderDbModel? model = models.SingleOrDefault();
        if (model == null)
        {
            return null;
        }

        _lockedOrders[orderId] = transaction.TransactionId;
        List<OrderItem> items = await GetItemsByOrderIdAsync(orderId, cancellationToken);
        return MapToDomain(model, items);
    }

    public async Task<List<OrderItem>> GetItemsByOrderIdAsync(Guid orderId, CancellationToken cancellationToken)
    {
        List<OrderItemDbModel> models = await _dbContext.OrderItems
            .AsNoTracking()
            .Where(item => item.OrderId == orderId)
            .Include(item => item.Units)
            .OrderBy(item => item.ProductId)
            .ToListAsync(cancellationToken);

        List<OrderItem> items = new List<OrderItem>();
        foreach (OrderItemDbModel model in models)
        {
            List<string> serialNumbers = model.Units
                .Select(unit => unit.SerialNumber)
                .OrderBy(serialNumber => serialNumber, StringComparer.Ordinal)
                .ToList();
            items.Add(new OrderItem(model.OrderId, model.ProductId, model.Price, model.Quantity, serialNumbers));
        }

        return items;
    }

    public async Task<OrderPage> GetPageAsync(OrderQueryFilter filter, CancellationToken cancellationToken)
    {
        if (!OrderReadRules.IsValidPagination(filter.PageNumber, filter.PageSize))
        {
            throw new ArgumentOutOfRangeException(nameof(filter));
        }

        int offset = checked((filter.PageNumber - 1) * filter.PageSize);
        IQueryable<OrderDbModel> query = _dbContext.Orders.AsNoTracking();
        if (filter.OrderId.HasValue)
        {
            query = query.Where(order => order.Id == filter.OrderId.Value);
        }

        if (filter.CustomerId.HasValue)
        {
            query = query.Where(order => order.UserId == filter.CustomerId.Value);
        }

        if (filter.Status.HasValue)
        {
            query = query.Where(order => order.Status == filter.Status.Value);
        }

        if (filter.From.HasValue)
        {
            DateTimeOffset from = filter.From.Value.ToUniversalTime();
            query = query.Where(order => order.CreatedAt >= from);
        }

        if (filter.To.HasValue)
        {
            DateTimeOffset to = filter.To.Value.ToUniversalTime();
            query = query.Where(order => order.CreatedAt <= to);
        }

        int totalCount = await query.CountAsync(cancellationToken);
        List<OrderDbModel> models = await query
            .OrderByDescending(order => order.CreatedAt)
            .ThenByDescending(order => order.Id)
            .Skip(offset)
            .Take(filter.PageSize)
            .Include(order => order.Items)
            .AsSplitQuery()
            .ToListAsync(cancellationToken);

        List<Order> items = new List<Order>();
        foreach (OrderDbModel model in models)
        {
            items.Add(MapToDomain(model, model.Items.OrderBy(item => item.ProductId)
                .Select(item => new OrderItem(model.Id, item.ProductId, item.Price, item.Quantity)).ToList()));
        }

        return new OrderPage(items, totalCount);
    }

    public async Task AddAsync(Order order, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        OrderDbModel model = new OrderDbModel
        {
            Id = order.Id,
            UserId = order.UserId,
            Status = order.Status,
            TotalProductAmount = order.TotalProductAmount,
            ShippingFee = order.ShippingFee,
            DiscountAmount = order.DiscountAmount,
            ProductDiscountAmount = order.ProductDiscountAmount,
            TotalAmount = order.TotalAmount,
            ShippingAddressSnapshot = order.ShippingAddressSnapshot,
            CreatedAt = order.CreatedAt,
            UpdatedAt = order.UpdatedAt,
            DeliveredAt = order.DeliveredAt,
            ApprovedBy = order.ApprovedBy,
            ApprovedAt = order.ApprovedAt,
            ShippedBy = order.ShippedBy,
            ShippedAt = order.ShippedAt,
            ShippingNote = order.ShippingNote,
            DeliveredBy = order.DeliveredBy,
            CancelledBy = order.CancelledBy,
            CancelledAt = order.CancelledAt
        };

        foreach (OrderItem item in order.Items)
        {
            model.Items.Add(new OrderItemDbModel
            {
                OrderId = order.Id,
                ProductId = item.ProductId,
                Price = item.Price,
                Quantity = item.Quantity
            });
        }

        await _dbContext.Orders.AddAsync(model, cancellationToken);
    }

    public async Task AddOrderItemUnitsAsync(List<OrderItemUnit> units, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        List<OrderItemUnitDbModel> models = new List<OrderItemUnitDbModel>();
        foreach (OrderItemUnit unit in units)
        {
            OrderItemUnitDbModel model = new OrderItemUnitDbModel
            {
                OrderId = unit.OrderId,
                ProductId = unit.ProductId,
                SerialNumber = unit.SerialNumber,
                Status = unit.Status
            };
            models.Add(model);
        }

        await _dbContext.OrderItemUnits.AddRangeAsync(models, cancellationToken);
    }

    public async Task UpdateAsync(Order order, CancellationToken cancellationToken)
    {
        IDbContextTransaction transaction = RequireTransaction();
        if (!_lockedOrders.TryGetValue(order.Id, out Guid lockTransactionId)
            || lockTransactionId != transaction.TransactionId)
        {
            throw new InvalidOperationException("Load and lock the order in the current transaction before updating it.");
        }

        OrderDbModel model = await _dbContext.Orders
            .SingleAsync(existing => existing.Id == order.Id, cancellationToken);

        // Purchasing snapshots and item/unit writes have separate ownership; lifecycle updates cannot overwrite them.
        model.Status = order.Status;
        model.UpdatedAt = order.UpdatedAt;
        model.DeliveredAt = order.DeliveredAt;
        model.ApprovedBy = order.ApprovedBy;
        model.ApprovedAt = order.ApprovedAt;
        model.ShippedBy = order.ShippedBy;
        model.ShippedAt = order.ShippedAt;
        model.ShippingNote = order.ShippingNote;
        model.DeliveredBy = order.DeliveredBy;
        model.CancelledBy = order.CancelledBy;
        model.CancelledAt = order.CancelledAt;
    }

    public async Task SaveChangesAsync(CancellationToken cancellationToken)
    {
        await _dbContext.SaveChangesAsync(cancellationToken);
    }

    private IDbContextTransaction RequireTransaction()
    {
        IDbContextTransaction? transaction = _dbContext.Database.CurrentTransaction;
        if (transaction == null)
        {
            throw new InvalidOperationException("An active Ordering transaction is required for order locking and updates.");
        }

        return transaction;
    }

    private static Order MapToDomain(OrderDbModel model, List<OrderItem> items)
    {
        return new Order(
            model.Id,
            model.UserId,
            model.Status,
            model.TotalProductAmount,
            model.ShippingFee,
            model.DiscountAmount,
            model.TotalAmount,
            model.ShippingAddressSnapshot,
            model.CreatedAt,
            model.UpdatedAt,
            items,
            model.ProductDiscountAmount,
            model.DeliveredAt,
            model.ApprovedBy, model.ApprovedAt, model.ShippedBy, model.ShippedAt,
            model.DeliveredBy, model.CancelledBy, model.CancelledAt, model.ShippingNote);
    }
}
