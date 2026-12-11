using PaymentRefundModule.Domain.Enums;

namespace PaymentRefundModule.Application.Services.Payments;

internal sealed record GatewayPaymentResult(GatewayPaymentStatus Status, string TransactionRef = "");
