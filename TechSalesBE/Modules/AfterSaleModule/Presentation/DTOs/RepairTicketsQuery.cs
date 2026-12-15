using AfterSaleModule.Domain.Constants;

namespace AfterSaleModule.Presentation.DTOs;

public sealed class RepairTicketsQuery
{
    public int PageNumber { get; set; } = RepairReadLimits.DefaultPageNumber;
    public int PageSize { get; set; } = RepairReadLimits.DefaultPageSize;
    public string? Status { get; set; }
    public string? ItemStatus { get; set; }
    public Guid? CustomerId { get; set; }
    public string? ContactPhone { get; set; }
    public string? SerialNumber { get; set; }
    public DateTimeOffset? From { get; set; }
    public DateTimeOffset? To { get; set; }
}
