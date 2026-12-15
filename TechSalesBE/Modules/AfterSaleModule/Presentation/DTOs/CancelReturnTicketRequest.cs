namespace AfterSaleModule.Presentation.DTOs;
public sealed record CancelReturnTicketRequest(string CancellationReason, bool AllItemsReturned);
