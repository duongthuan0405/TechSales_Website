using AfterSaleModule.Contracts;
using TechSalesBE.WebAPI.Integration;
using Xunit;

namespace ModuleContracts.Tests;

public sealed class ReturnRefundSourceAdapterTests
{
    [Fact]
    public async Task Adapter_maps_authoritative_return_summary_and_passes_candidate_paging()
    {
        Source source = new Source();
        ReturnRefundSourceAdapter adapter = new ReturnRefundSourceAdapter(source, source);
        var result = await adapter.GetAsync(source.TicketId);
        Assert.NotNull(result);
        Assert.Equal(source.OrderId, result.OrderId);
        Assert.Equal(300000, result.ApprovedAmount);
        Assert.True(result.ReadyForRefund);
        Assert.Equal("PROCESSING", result.Status);
        Assert.Equal(source.TicketId, Assert.Single(await adapter.GetCandidateIdsAsync(100, 50)));
        Assert.Equal((100, 50), source.Page);
    }

    [Fact]
    public async Task Missing_return_remains_missing_without_inventing_zero_money()
    {
        Source source = new Source();
        ReturnRefundSourceAdapter adapter = new ReturnRefundSourceAdapter(source, source);
        Assert.Null(await adapter.GetAsync(Guid.NewGuid()));
    }

    private sealed class Source : IReturnRefundSummary, IReturnRefundCandidates
    {
        public Guid TicketId { get; } = Guid.NewGuid();
        public Guid OrderId { get; } = Guid.NewGuid();
        public (int Offset, int Limit) Page { get; private set; }
        public Task<ReturnRefundSummary?> GetAsync(Guid ticketId, CancellationToken cancellationToken = default)
        {
            ReturnRefundSummary? result = null;
            if (ticketId == TicketId)
            {
                result = new ReturnRefundSummary(TicketId, OrderId, Guid.NewGuid(), "Contact", "0900000000", null,
                    "PROCESSING", 300000, true, new List<ReturnRefundItemSummary>(), new List<ReturnRefundRemainingStep>());
            }
            return Task.FromResult(result);
        }
        public Task<List<Guid>> GetIdsAsync(int offset, int limit, CancellationToken cancellationToken = default)
        {
            Page = (offset, limit);
            return Task.FromResult(new List<Guid> { TicketId });
        }
    }
}
