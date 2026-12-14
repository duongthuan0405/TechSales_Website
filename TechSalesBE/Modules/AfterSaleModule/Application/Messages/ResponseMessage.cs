namespace AfterSaleModule.Application.Messages;

internal static class ResponseMessage
{
    public const string ReturnInventoryProcessed = "Đã xử lý yêu cầu nhận kho; xem kết quả từng chiếc để biết phần cần thử lại.";
    public const string ReturnItemsDelivered = "Đã ghi nhận giao lại hàng bị từ chối.";
    public const string SerialLookupCompleted = "Tra cứu serial thành công.";
    public const string ReturnTicketCreated = "Tạo phiếu tiếp nhận trả hàng thành công.";
    public const string ReturnTicketsRetrieved = "Lấy danh sách phiếu trả hàng thành công.";
    public const string ReturnTicketRetrieved = "Lấy chi tiết phiếu trả hàng thành công.";
    public const string ReturnTicketReviewed = "Chốt kết quả kiểm tra và tiền được duyệt thành công.";
}
