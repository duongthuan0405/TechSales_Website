using AfterSaleModule.Domain.Constants;

namespace AfterSaleModule.Domain.Exceptions;

internal static partial class DomainExceptionMessage
{
    public const string ReturnCancelled = "Phiếu đã hủy, không đủ điều kiện hoàn tiền.";
    public const string ReturnReviewRequired = "Chờ chốt kiểm tra và tiền được duyệt.";
    public const string ReturnInventoryRequired = "Chờ xác nhận nhận chiếc hàng vào kho.";
    public const string ReturnRejectedHandoverRequired = "Chờ giao lại chiếc bị từ chối cho khách.";
    public const string ReturnRefundIntegrationRequired = "Có tiền được duyệt dương; chờ chủ dự án ghép xử lý Refund thực tế, chưa thể hoàn tất phiếu.";
    public const string InvalidReturnIdentity = "Mã phiếu, đơn hàng, chủ hàng, sản phẩm hoặc nhân viên không hợp lệ.";
    public static string InvalidReturnContact =>
        $"Tên người liên hệ và số điện thoại không được để trống; tối đa {AfterSaleFieldLimits.ContactNameLength} và {AfterSaleFieldLimits.ContactPhoneLength} ký tự.";
    public const string InvalidReturnReason = "Vui lòng nhập lý do tiếp nhận hoặc hủy phiếu trả hàng.";
    public const string InvalidReturnContactNote = "Ghi chú liên hệ chứa ký tự không hợp lệ.";
    public const string ReturnPricingUnavailable = "Snapshot giá mua, serial đã giao hoặc phần giảm tiền hàng bị thiếu/không nhất quán; không thể tính tiền được duyệt.";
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
    public const string SerialNoSale = "Chưa tìm thấy đơn mua của chiếc hàng này.";
    public const string SerialOrderNotDelivered = "Lần bán hiện tại chưa ở trạng thái đã giao; không được dùng lại chủ của đơn cũ.";
    public const string SerialUnitNotFound = "Không tìm thấy thiết bị tương ứng trong Inventory.";
    public const string SerialUnitNotSold = "Thiết bị không còn ở trạng thái đã bán.";
    public const string SerialAlreadyReturned = "Chiếc hàng đã được nhận trả ở lần bán hiện tại.";
    public const string SerialHeldByTicket = "Chiếc hàng đang được phiếu Return hoặc Repair giữ, chưa xử lý kho hoặc giao lại khách.";
}
