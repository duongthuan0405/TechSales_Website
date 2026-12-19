using MediatR;
namespace PaymentRefundModule.Application.UseCases.ConfirmManualRefund;

internal sealed record ConfirmManualRefund_UCInput(Guid Id, Guid ActorId, string Reference) : IRequest<ConfirmManualRefund_UCOutput>;
