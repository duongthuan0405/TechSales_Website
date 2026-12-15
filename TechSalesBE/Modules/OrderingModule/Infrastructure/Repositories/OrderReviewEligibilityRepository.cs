using Microsoft.EntityFrameworkCore;
using OrderingModule.Application.Repositories;
using OrderingModule.Domain.Enums;
using OrderingModule.Infrastructure.Persistence;

namespace OrderingModule.Infrastructure.Repositories;

internal sealed class OrderReviewEligibilityRepository : IOrderReviewEligibilityRepository
{
    private readonly OrderingDbContext _dbContext;

    public OrderReviewEligibilityRepository(OrderingDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public Task<List<OrderStatus>> GetPurchaseStatusesAsync(
        Guid customerId, Guid productId, CancellationToken cancellationToken)
    {
        // Chỉ lấy các trạng thái khác nhau, không tải toàn bộ lịch sử đơn hoặc serial.
        return _dbContext.OrderItems
            .AsNoTracking()
            .Where(item => item.ProductId == productId && item.Order.UserId == customerId)
            .Select(item => item.Order.Status)
            .Distinct()
            .ToListAsync(cancellationToken);
    }
}
