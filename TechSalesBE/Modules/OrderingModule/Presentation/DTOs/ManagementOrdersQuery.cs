using OrderingModule.Domain.Constants;

namespace OrderingModule.Presentation.DTOs;

public sealed class ManagementOrdersQuery
{
    public Guid? OrderId { get; set; }
    public Guid? CustomerId { get; set; }
    public string? Status { get; set; }
    public DateTimeOffset? From { get; set; }
    public DateTimeOffset? To { get; set; }
    public int PageNumber { get; set; } = 1;
    public int PageSize { get; set; } = OrderQueryLimits.DefaultPageSize;
}
