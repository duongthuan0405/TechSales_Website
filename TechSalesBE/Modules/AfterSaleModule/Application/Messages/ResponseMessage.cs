namespace AfterSaleModule.Application.Messages;

internal static class ResponseMessage
{
    public const string ReturnTicketCancelled = "Đã hủy tiếp nhận và ghi nhận trả đủ hàng cho khách.";
    public const string ReturnCompletionChecked = "Đã kiểm tra hoàn tất; xem trạng thái và các bước còn chờ.";
    public const string ReturnInventoryProcessed = "Đã xử lý yêu cầu nhận kho; xem kết quả từng chiếc để biết phần cần thử lại.";
    public const string ReturnItemsDelivered = "Đã ghi nhận giao lại hàng bị từ chối.";
    public const string SerialLookupCompleted = "Tra cứu serial thành công.";
    public const string ReturnTicketCreated = "Tạo phiếu tiếp nhận trả hàng thành công.";
    public const string ReturnTicketsRetrieved = "Lấy danh sách phiếu trả hàng thành công.";
    public const string ReturnTicketRetrieved = "Lấy chi tiết phiếu trả hàng thành công.";
    public const string ReturnTicketReviewed = "Chốt kết quả kiểm tra và tiền được duyệt thành công.";
    public const string RepairTicketCreated = "Tạo phiếu tiếp nhận sửa chữa thành công.";
    public const string RepairItemReviewed = "Đã cập nhật kết quả kiểm tra và báo giá thiết bị sửa chữa.";
    public const string RepairQuoteApproved = "Đã ghi nhận khách hàng đồng ý với báo giá sửa chữa.";
    public const string RepairItemStarted = "Đã bắt đầu sửa chữa thiết bị.";
    public const string RepairItemFinished = "Đã ghi nhận thiết bị sửa xong và chờ khách nhận.";
    public const string RepairBillingRetrieved = "Lấy thông tin phí sửa chữa thành công.";
    public const string RepairItemsDelivered = "Đã ghi nhận bàn giao thiết bị sửa chữa.";
    public const string RepairItemCancelled = "Đã hủy tiếp nhận thiết bị sửa chữa.";
    public const string CancelledRepairItemsDelivered = "Đã ghi nhận trả lại các thiết bị sửa chữa đã hủy.";
    public const string RepairTicketsRetrieved = "Lấy danh sách phiếu sửa chữa thành công.";
    public const string RepairTicketRetrieved = "Lấy chi tiết phiếu sửa chữa thành công.";
}
