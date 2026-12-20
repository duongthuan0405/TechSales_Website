namespace PaymentRefundModule.Application.UseCases.CreateReturnRefund;

internal sealed record CreateReturnRefund_UCOutput(Guid ReturnTicketId, Guid OrderId, Guid? RefundId,
    long Amount, string? Status, bool Created);
