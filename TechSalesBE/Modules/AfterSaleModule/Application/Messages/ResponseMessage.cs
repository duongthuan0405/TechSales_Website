namespace AfterSaleModule.Application.Messages;

internal static class ResponseMessage
{
    public const string SerialLookupCompleted = "Tra cứu serial thành công.";
    public const string ReturnTicketCreated = "Tạo phiếu tiếp nhận trả hàng thành công.";
    public const string ReturnTicketsRetrieved = "Lấy danh sách phiếu trả hàng thành công.";
    public const string ReturnTicketRetrieved = "Lấy chi tiết phiếu trả hàng thành công.";
    public const string ReturnTicketReviewed = "Chốt kết quả kiểm tra và tiền được duyệt thành công.";
}
