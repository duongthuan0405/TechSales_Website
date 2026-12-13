using ReportingModule.Domain.ValueObjects;

namespace ReportingModule.Application.Ports;

public interface IReportingProductBrands
{
    Task<List<ReportingProductBrand>> ReadBrandsAsync(List<Guid> productIds, CancellationToken cancellationToken);
}
