using AfterSaleModule.Domain.Constants;

namespace AfterSaleModule.Domain.Exceptions;

internal static partial class DomainExceptionMessage
{
    public const string InvalidReturnIdentity = "Mã phiếu, đơn hàng, chủ hàng, sản phẩm hoặc nhân viên không hợp lệ.";
    public static string InvalidReturnContact =>
        $"Tên người liên hệ và số điện thoại không được để trống; tối đa {AfterSaleFieldLimits.ContactNameLength} và {AfterSaleFieldLimits.ContactPhoneLength} ký tự.";
    public const string InvalidReturnReason = "Vui lòng nhập lý do tiếp nhận hoặc hủy phiếu trả hàng.";
    public const string InvalidReturnItems = "Phiếu trả hàng phải có hàng, không được trùng sản phẩm và serial.";
    public static string InvalidReturnSerial =>
        $"Serial không được để trống, chứa ký tự rỗng hoặc vượt quá {AfterSaleFieldLimits.SerialNumberLength} ký tự.";
    public const string ReturnOrderMismatch = "Các chiếc hàng phải thuộc cùng một đơn đã giao và cùng một chủ hàng.";
    public const string ReturnUnitUnavailable = "Chiếc hàng chưa được giao, đã nhận trả hoặc đang được phiếu khác giữ.";
    public const string InvalidReturnState = "Trạng thái phiếu trả hàng không cho phép thao tác này.";
    public const string InvalidReturnReview = "Cần chốt đầy đủ từng chiếc: nhận trả phải có hướng kho, từ chối phải có lý do và tiền được duyệt bằng 0.";
    public const string ReturnReviewConflict = "Kết quả kiểm tra đã chốt; không được thay đổi quyết định, tiền hoặc hướng xử lý kho.";
    public const string InvalidReturnAmount = "Tiền được duyệt phải được chốt và không được âm.";
    public const string ReturnAmountOverflow = "Tổng tiền được duyệt vượt giới hạn cho phép.";
    public const string InvalidReturnSelection = "Danh sách hàng phải đúng phiếu, không rỗng, không trùng và phù hợp thao tác.";
    public const string ReturnHandoverRequired = "Chỉ được hủy sau khi đã thực trả toàn bộ hàng cho khách.";
    public const string ReturnCancellationConflict = "Phiếu đã hủy; không được thay đổi lý do hoặc dấu vết hủy.";
}
