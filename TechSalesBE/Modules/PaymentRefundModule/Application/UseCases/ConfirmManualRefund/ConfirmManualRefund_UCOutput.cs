using PaymentRefundModule.Application.Services;
using System.Text.Json.Serialization;
namespace PaymentRefundModule.Application.UseCases.ConfirmManualRefund;

internal sealed record ConfirmManualRefund_UCOutput(RefundDetails Refund, [property: JsonIgnore] bool Changed = false);
