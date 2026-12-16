namespace AfterSaleModule.Application.UseCases.CancelReturnTicket;
public sealed record CancelReturnTicket_UCOutput(Guid Id, string Status, string? CancellationReason, Guid? CancelledBy,
    DateTimeOffset? CancelledAt, List<CancelledReturnItem> Items);
public sealed record CancelledReturnItem(Guid ItemId, DateTimeOffset? ReturnedToCustomerAt);
