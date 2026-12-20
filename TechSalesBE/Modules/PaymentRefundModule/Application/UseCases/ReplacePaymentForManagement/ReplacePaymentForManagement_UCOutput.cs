namespace PaymentRefundModule.Application.UseCases.ReplacePaymentForManagement;

internal sealed record ReplacePaymentForManagement_UCOutput(Guid PaymentId, Guid? ReplacedPaymentId);
