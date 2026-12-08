namespace OrderingModule.Presentation.DTOs;

public sealed class ApproveOrderRequest
{
    public List<ApproveOrderUnitRequest?>? Units { get; init; }
}

public sealed class ApproveOrderUnitRequest
{
    public Guid ProductId { get; init; }
    public string? SerialNumber { get; init; }
}
