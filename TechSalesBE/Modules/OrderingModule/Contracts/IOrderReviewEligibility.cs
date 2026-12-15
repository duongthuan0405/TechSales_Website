namespace OrderingModule.Contracts;

public interface IOrderReviewEligibility
{
    /// <summary>
    /// Kiểm tra khách có đơn đã giao chứa sản phẩm hay không.
    /// CustomerId phải lấy từ danh tính đã xác thực tại bên gọi.
    /// Chỉ xét đơn của khách; không trả dữ liệu đơn của người khác hoặc serial.
    /// </summary>
    /// <remarks>
    /// Không yêu cầu OrderId: một đơn DELIVERED bất kỳ của khách chứa sản phẩm là đủ.
    /// Mã rỗng gây lỗi validation BAD_REQUEST. Lỗi dữ liệu/hạ tầng và hủy tác vụ được truyền
    /// về bên gọi, không chuyển thành kết quả không đủ điều kiện.
    /// </remarks>
    Task<OrderReviewEligibilityResult> CheckAsync(
        Guid customerId, Guid productId, CancellationToken cancellationToken = default);
}

public sealed record OrderReviewEligibilityResult(OrderReviewEligibilityStatus Status)
{
    public bool IsEligible => Status == OrderReviewEligibilityStatus.Eligible;
}

public enum OrderReviewEligibilityStatus
{
    /// <summary>Không có đơn của khách chứa sản phẩm; không tiết lộ đơn của khách khác.</summary>
    NoMatchingOrder,

    /// <summary>Có đơn của khách chứa sản phẩm nhưng chưa có đơn DELIVERED.</summary>
    NotDelivered,

    /// <summary>Có ít nhất một đơn DELIVERED của khách chứa sản phẩm.</summary>
    Eligible
}
