using MediatR;
namespace PaymentRefundModule.Application.UseCases.ConfirmCancellationRefund;

internal sealed record ConfirmCancellationRefund_UCInput(Guid Id, Guid ActorId, string Reference) : IRequest<ConfirmCancellationRefund_UCOutput>;
