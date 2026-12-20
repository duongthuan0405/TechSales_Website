using CommonModule.BusinessExceptions;
using MediatR;
using PaymentRefundModule.Application.Ports;
using PaymentRefundModule.Application.Exceptions;
using PaymentRefundModule.Application.Services;

namespace PaymentRefundModule.Application.UseCases.GetMyRefunds;

internal sealed class GetMyRefunds_UCHandler : IRequestHandler<GetMyRefunds_UCInput, List<RefundDetails>>
{
    private readonly IOrderOwnershipPort _orders;
    private readonly IRefundManagementService _refunds;

    public GetMyRefunds_UCHandler(IOrderOwnershipPort orders, IRefundManagementService refunds)
    {
        _orders = orders;
        _refunds = refunds;
    }

    public async Task<List<RefundDetails>> Handle(GetMyRefunds_UCInput request,
        CancellationToken cancellationToken)
    {
        if (!await _orders.IsOwnedByCustomerAsync(request.OrderId, request.CustomerId, cancellationToken))
        {
            throw new BusinessException(BusinessExceptionCode.NOT_FOUND, BusinessExceptionMessage.RefundOrderNotFound);
        }

        return await _refunds.GetForOrderAsync(request.OrderId, cancellationToken);
    }
}
