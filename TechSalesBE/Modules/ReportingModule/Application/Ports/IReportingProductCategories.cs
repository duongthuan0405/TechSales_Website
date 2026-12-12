using ReportingModule.Domain.ValueObjects;

namespace ReportingModule.Application.Ports;

public interface IReportingProductCategories
{
    Task<List<ReportingProductCategory>> ReadCategoriesAsync(List<Guid> productIds, CancellationToken cancellationToken);
}
