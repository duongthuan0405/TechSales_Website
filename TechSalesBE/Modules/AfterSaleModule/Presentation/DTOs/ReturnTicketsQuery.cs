using AfterSaleModule.Domain.Constants;

namespace AfterSaleModule.Presentation.DTOs;

public sealed class ReturnTicketsQuery
{
    public int PageNumber { get; set; } = ReturnReadLimits.DefaultPageNumber;
    public int PageSize { get; set; } = ReturnReadLimits.DefaultPageSize;
    public string? Status { get; set; }
    public Guid? OrderId { get; set; }
    public Guid? CustomerId { get; set; }
    public string? ContactPhone { get; set; }
    public DateTimeOffset? From { get; set; }
    public DateTimeOffset? To { get; set; }
}
