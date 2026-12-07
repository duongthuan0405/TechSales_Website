namespace OrderingModule.Contracts;

public interface IOrderPaymentQuery
{
    /// <summary>
    /// Đọc số tiền và trạng thái đơn của khách để bên Payment xử lý.
    /// CustomerId phải lấy từ danh tính đã xác thực. Không trả snapshot khi đơn không tồn tại hoặc không thuộc khách.
    /// </summary>
    Task<OrderPaymentQueryResult> CheckAsync(
        Guid orderId, Guid customerId, CancellationToken cancellationToken = default);
}

public sealed record OrderPaymentQueryResult(OrderPaymentQueryStatus Status, OrderPaymentSnapshot? Order);

public enum OrderPaymentQueryStatus
{
    NotFound,
    NotOwned,
    Found
}

public sealed record OrderPaymentSnapshot(Guid Id, Guid CustomerId, long TotalAmount, OrderPaymentState State);

public enum OrderPaymentState
{
    Pending,
    Approved,
    Shipping,
    Delivered,
    Cancelled
}
