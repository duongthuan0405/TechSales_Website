using ReportingModule.Domain.Constants;

namespace ReportingModule.Presentation.DTOs;

public sealed class TopSellingProductsQuery : ReportPeriodQuery
{
    public int Top { get; set; } = TopProductsLimits.Default;
}
