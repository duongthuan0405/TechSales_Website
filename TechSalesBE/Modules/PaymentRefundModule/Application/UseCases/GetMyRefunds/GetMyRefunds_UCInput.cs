using MediatR;
using PaymentRefundModule.Application.Services;

namespace PaymentRefundModule.Application.UseCases.GetMyRefunds;

internal sealed record GetMyRefunds_UCInput(Guid CustomerId, Guid OrderId) : IRequest<List<RefundDetails>>;
