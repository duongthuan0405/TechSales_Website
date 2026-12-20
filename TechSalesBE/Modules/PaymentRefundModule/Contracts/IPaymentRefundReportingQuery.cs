namespace PaymentRefundModule.Contracts;

/// <summary>
/// Truy vấn chỉ đọc phục vụ báo cáo. Kỳ báo cáo nhận khoảng UTC nửa mở [fromInclusive, toExclusive).
/// Danh sách rỗng thể hiện truy vấn thành công và không có giao dịch phù hợp. Lỗi nguồn phải được báo cho consumer.
/// </summary>
public interface IPaymentRefundReportingQuery
{
    /// <summary>
    /// Đọc mọi Payment SUCCESS có CompletedAt trong kỳ, bao gồm CASH và thanh toán online.
    /// Trả cả Payment SUCCESS thiếu CompletedAt để Reporting báo lỗi dữ liệu nguồn.
    /// </summary>
    Task<List<ReportingPaymentTransaction>> GetSuccessfulPaymentsInPeriodAsync(DateTimeOffset fromInclusive,
        DateTimeOffset toExclusive, CancellationToken cancellationToken);

    /// <summary>
    /// Đọc mọi Payment ORDER/REPAIR SUCCESS liên kết với các ID nguồn tương ứng, kể cả thanh toán ngoài kỳ.
    /// Giữ riêng từng Payment ID và số tiền. Trả danh sách rỗng khi cả hai lô ID rỗng.
    /// </summary>
    Task<List<ReportingPaymentTransaction>> GetSuccessfulPaymentsBySourcesAsync(List<Guid> orderIds,
        List<Guid> repairTicketIds, CancellationToken cancellationToken);

    /// <summary>
    /// Đọc mọi Refund SUCCESS có CompletedAt trong kỳ.
    /// Trả cả Refund SUCCESS thiếu CompletedAt để Reporting báo lỗi dữ liệu nguồn.
    /// </summary>
    Task<List<ReportingRefundTransaction>> GetSuccessfulRefundsInPeriodAsync(DateTimeOffset fromInclusive,
        DateTimeOffset toExclusive, CancellationToken cancellationToken);

    /// <summary>
    /// Đọc Refund theo CreatedAt trong kỳ và trạng thái hiện tại PENDING, FAILED hoặc CANCELLED.
    /// </summary>
    Task<List<ReportingRefundTransaction>> GetNonSuccessfulRefundsCreatedInPeriodAsync(DateTimeOffset fromInclusive,
        DateTimeOffset toExclusive, CancellationToken cancellationToken);
}

/// <summary>
/// Type là ORDER hoặc REPAIR. Giữ giá trị null khi nguồn thiếu loại hoặc liên kết để consumer phát hiện dữ liệu lỗi.
/// Amount là số nguyên VNĐ. RepairTicketId là ID phiếu sửa mà Payment liên kết.
/// </summary>
public sealed record ReportingPaymentTransaction(Guid Id, string? Type, Guid? OrderId, Guid? RepairTicketId,
    long Amount, DateTimeOffset? CompletedAt);

/// <summary>
/// Type là ORDER_RETURN hoặc ORDER_CANCELATION. Status giữ đúng trạng thái giao dịch hiện tại.
/// Amount là số nguyên VNĐ. Giữ các giá trị thiếu từ nguồn để consumer kiểm tra.
/// </summary>
public sealed record ReportingRefundTransaction(Guid Id, string? Type, Guid? OrderId, Guid? ReturnTicketId,
    string Status, long Amount, DateTimeOffset CreatedAt, DateTimeOffset? CompletedAt);
