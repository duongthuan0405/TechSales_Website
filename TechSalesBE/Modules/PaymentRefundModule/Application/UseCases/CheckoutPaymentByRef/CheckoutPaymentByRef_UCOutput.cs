namespace PaymentRefundModule.Application.UseCases.CheckoutPaymentByRef;

internal sealed record CheckoutPaymentByRef_UCOutput(Guid PaymentId, string PaymentUrl);
