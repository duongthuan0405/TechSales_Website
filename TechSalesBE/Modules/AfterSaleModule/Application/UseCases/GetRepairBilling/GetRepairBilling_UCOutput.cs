namespace AfterSaleModule.Application.UseCases.GetRepairBilling;

public sealed record GetRepairBilling_UCOutput(
    Guid RepairTicketId,
    Guid CustomerId,
    long? AmountPayable,
    bool ReadyToPay,
    List<GetRepairBillingItemOutput> Items,
    List<GetRepairBillingReasonOutput> Reasons);

public sealed record GetRepairBillingItemOutput(
    Guid RepairTicketItemId,
    string Status,
    long? Amount,
    bool IsValid,
    List<GetRepairBillingReasonOutput> Reasons);

public sealed record GetRepairBillingReasonOutput(string Code, string Message);
