namespace PromotionModule.Application.Exceptions;

internal static class VoucherUsageMessage
{
    internal const string Invalid = "Thông tin sử dụng voucher không hợp lệ.";
    internal const string Conflict = "Lượt sử dụng voucher của đơn không khớp hoặc đã được hoàn.";
    internal const string NotFound = "Không tìm thấy voucher.";
}
