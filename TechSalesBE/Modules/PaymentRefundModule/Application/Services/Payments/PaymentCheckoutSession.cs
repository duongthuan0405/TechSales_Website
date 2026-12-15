namespace PaymentRefundModule.Application.Services.Payments;

internal sealed record PaymentCheckoutSession(Guid PaymentId, string PaymentUrl);
