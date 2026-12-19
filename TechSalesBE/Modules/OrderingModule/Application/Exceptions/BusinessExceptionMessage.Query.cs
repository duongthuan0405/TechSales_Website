using OrderingModule.Domain.Constants;

namespace OrderingModule.Application.Exceptions;

internal static partial class BusinessExceptionMessage
{
    public const string InvalidOrderId = "Mã đơn hàng không hợp lệ.";
    public const string InvalidStatus = "Trạng thái đơn hàng không hợp lệ.";
    public const string InvalidPageNumber = "Số trang phải lớn hơn 0.";
    public static string InvalidPageSize => $"Số phần tử mỗi trang phải từ 1 đến {OrderQueryLimits.MaximumPageSize}.";
    public const string InvalidPagination = "Thông tin phân trang vượt giới hạn cho phép.";
    public const string InvalidDateRange = "Thời gian bắt đầu phải nhỏ hơn hoặc bằng thời gian kết thúc.";
    public const string OrderNotFound = "Không tìm thấy đơn hàng.";
    public const string OrderNotOwned = "Bạn không có quyền xem đơn hàng này.";
    public const string OrderCancellationNotOwned = "Bạn không có quyền hủy đơn hàng này.";
}
