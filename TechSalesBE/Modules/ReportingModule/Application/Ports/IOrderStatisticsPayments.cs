using ReportingModule.Domain.ValueObjects;

namespace ReportingModule.Application.Ports;

public interface IOrderStatisticsPayments
{
    /// <summary>Đọc mọi Payment ORDER SUCCESS cho các ID yêu cầu, không giới hạn kỳ thu tiền.</summary>
    Task<List<SuccessfulOrderPayment>> ReadSuccessfulPaymentsAsync(List<Guid> orderIds,
        CancellationToken cancellationToken);
}
