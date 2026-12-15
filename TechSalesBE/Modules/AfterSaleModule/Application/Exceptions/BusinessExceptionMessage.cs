using AfterSaleModule.Domain.Exceptions;
using AfterSaleModule.Domain.Constants;

namespace AfterSaleModule.Application.Exceptions;

internal static class BusinessExceptionMessage
{
    public const string ReturnInventoryRetryCode = "AFTERSALE.INVENTORY_RETRY_REQUIRED";
    public const string ReturnInventoryRetry = "Chưa xác nhận được kết quả nhận kho. Thử lại cùng phiếu; hệ thống dùng lại mã từng chiếc để tránh cộng kho trùng.";
    public static string InvalidSerial => DomainExceptionMessage.InvalidReturnSerial;
    public const string InvalidProductId = "Mã sản phẩm dùng để tra cứu không hợp lệ.";
    public const string InvalidActorId = "Danh tính người thực hiện không hợp lệ.";
    public const string ReturnTicketNotFound = "Không tìm thấy phiếu trả hàng trong phạm vi được phép xem.";
    public const string InvalidReturnId = "Mã phiếu, đơn hàng hoặc khách hàng không hợp lệ.";
    public const string InvalidReturnFilter = "Bộ lọc trạng thái, liên hệ hoặc khoảng thời gian không hợp lệ.";
    public static string InvalidReturnPage => $"Trang và số dòng không hợp lệ; mỗi trang tối đa {ReturnReadLimits.MaximumPageSize} dòng.";
    public static string InvalidReturnContact => DomainExceptionMessage.InvalidReturnContact;
    public static string InvalidRepairContact => DomainExceptionMessage.InvalidRepairContact;
    public static string InvalidRepairOptionalText => DomainExceptionMessage.InvalidRepairOptionalText;
    public static string InvalidRepairItems => DomainExceptionMessage.InvalidRepairItems;
    public const string InvalidReturnReason = DomainExceptionMessage.InvalidReturnReason;
    public const string InvalidReturnItems = DomainExceptionMessage.InvalidReturnItems;
    public const string InvalidReturnContactNote = DomainExceptionMessage.InvalidReturnContactNote;
}
