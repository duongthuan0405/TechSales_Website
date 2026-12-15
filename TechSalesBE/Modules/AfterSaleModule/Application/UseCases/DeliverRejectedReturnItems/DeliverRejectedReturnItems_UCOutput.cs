namespace AfterSaleModule.Application.UseCases.DeliverRejectedReturnItems;
public sealed record DeliverRejectedReturnItems_UCOutput(Guid Id, List<ReturnHandoverItem> Items);
public sealed record ReturnHandoverItem(Guid ItemId, DateTimeOffset? ReturnedToCustomerAt);
