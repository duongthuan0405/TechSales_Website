using AfterSaleModule.Contracts;
using AfterSaleModule.Application.UseCases.GetReturnRefundSummary;
using MediatR;
namespace AfterSaleModule.Application.Services;
internal sealed class ReturnRefundSummaryQuery : IReturnRefundSummary
{
    private readonly ISender _sender;
    public ReturnRefundSummaryQuery(ISender sender)
    {
        _sender = sender;
    }
    public async Task<ReturnRefundSummary?> GetAsync(Guid ticketId, CancellationToken cancellationToken = default)
    {
        GetReturnRefundSummary_UCOutput output = await _sender.Send(new GetReturnRefundSummary_UCInput(ticketId), cancellationToken);
        return output.Summary;
    }
}
