using PaymentRefundModule.Application.Services;
namespace PaymentRefundModule.Application.UseCases.ConfirmManualRefund;

internal sealed record ConfirmManualRefund_UCOutput(RefundDetails Refund);
