using ReportingModule.Domain.ValueObjects;

namespace ReportingModule.Application.Ports;

public interface ICashFlowTransactions
{
    /// <summary>
    /// Đọc Payment và Refund SUCCESS trong khoảng UTC [fromInclusive, toExclusive).
    /// Trả giao dịch thiếu dữ liệu bắt buộc cho Reporting kiểm tra hoặc báo lỗi nguồn.
    /// Chỉ trả hai danh sách rỗng khi nguồn đọc thành công và kỳ không có giao dịch.
    /// </summary>
    Task<CashFlowTransactions> ReadAsync(DateTimeOffset fromInclusive, DateTimeOffset toExclusive,
        CancellationToken cancellationToken);
}
