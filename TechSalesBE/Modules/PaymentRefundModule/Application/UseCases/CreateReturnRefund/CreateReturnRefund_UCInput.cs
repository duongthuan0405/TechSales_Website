using MediatR;

namespace PaymentRefundModule.Application.UseCases.CreateReturnRefund;

internal sealed record CreateReturnRefund_UCInput(Guid ReturnTicketId) : IRequest<CreateReturnRefund_UCOutput>;
