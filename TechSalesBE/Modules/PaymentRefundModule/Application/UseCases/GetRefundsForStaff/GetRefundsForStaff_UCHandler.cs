using MediatR;
using PaymentRefundModule.Application.Services;
namespace PaymentRefundModule.Application.UseCases.GetRefundsForStaff;

internal sealed class GetRefundsForStaff_UCHandler : IRequestHandler<GetRefundsForStaff_UCInput, GetRefundsForStaff_UCOutput>
{
    private readonly IRefundManagementService _refunds;
    public GetRefundsForStaff_UCHandler(IRefundManagementService refunds)
    {
        _refunds = refunds;
    }
    public async Task<GetRefundsForStaff_UCOutput> Handle(GetRefundsForStaff_UCInput request, CancellationToken cancellationToken)
    {
        return new GetRefundsForStaff_UCOutput(await _refunds.GetPageAsync(request.PageNumber, request.PageSize, request.OrderId, request.Status, cancellationToken));
    }
}
