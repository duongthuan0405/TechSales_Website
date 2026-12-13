using ReportingModule.Domain.ValueObjects;

namespace ReportingModule.Application.Ports;

public interface IReportingProductNames
{
    Task<List<ReportingProductName>> ReadAsync(List<Guid> productIds, CancellationToken cancellationToken);
}
