using AfterSaleModule.Contracts;
using PaymentRefundModule.Application.Ports;

namespace TechSalesBE.WebAPI.Integration;

internal sealed class ReturnRefundSourceAdapter : IReturnRefundSource
{
    private readonly IReturnRefundSummary _summary;
    private readonly IReturnRefundCandidates _candidates;
    public ReturnRefundSourceAdapter(IReturnRefundSummary summary, IReturnRefundCandidates candidates)
    {
        _summary = summary;
        _candidates = candidates;
    }

    public async Task<ReturnRefundSource?> GetAsync(Guid ticketId, CancellationToken cancellationToken = default)
    {
        ReturnRefundSummary? summary = await _summary.GetAsync(ticketId, cancellationToken);
        if (summary == null)
        {
            return null;
        }
        return new ReturnRefundSource(summary.TicketId, summary.OrderId, summary.Status,
            summary.ApprovedRefundAmount, summary.ReadyForRefund);
    }

    public Task<List<Guid>> GetCandidateIdsAsync(int offset, int limit, CancellationToken cancellationToken = default)
    {
        return _candidates.GetIdsAsync(offset, limit, cancellationToken);
    }
}
