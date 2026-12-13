using ReportingModule.Domain.ValueObjects;

namespace ReportingModule.Application.Ports;

public interface IOrderStatisticsSource
{
    /// <summary>Đọc toàn bộ đơn tạo trong khoảng UTC [fromInclusive, toExclusive), kèm trạng thái hiện tại.</summary>
    Task<List<StatisticsOrder>> ReadOrdersAsync(DateTimeOffset fromInclusive, DateTimeOffset toExclusive,
        CancellationToken cancellationToken);
}
