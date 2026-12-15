using OrderingModule.Domain.Constants;

namespace OrderingModule.Presentation.DTOs;

public sealed class MyOrdersQuery
{
    public string? Status { get; set; }
    public int PageNumber { get; set; } = 1;
    public int PageSize { get; set; } = OrderQueryLimits.DefaultPageSize;
}
