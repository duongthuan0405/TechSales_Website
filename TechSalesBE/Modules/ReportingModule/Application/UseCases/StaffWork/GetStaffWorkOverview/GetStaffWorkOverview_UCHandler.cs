using MediatR;
using ReportingModule.Application.Ports;
using ReportingModule.Domain.Rules;
using ReportingModule.Domain.ValueObjects;

namespace ReportingModule.Application.UseCases.StaffWork.GetStaffWorkOverview;

internal sealed class GetStaffWorkOverview_UCHandler
    : IRequestHandler<GetStaffWorkOverview_UCInput, GetStaffWorkOverview_UCOutput>
{
    private readonly IStaffWorkSource _source;

    public GetStaffWorkOverview_UCHandler(IStaffWorkSource source)
    {
        _source = source;
    }

    public async Task<GetStaffWorkOverview_UCOutput> Handle(GetStaffWorkOverview_UCInput request,
        CancellationToken cancellationToken)
    {
        StaffWorkCounts counts = await _source.ReadAsync(cancellationToken);
        StaffWorkOverviewRules.EnsureValid(counts);
        return new GetStaffWorkOverview_UCOutput(
            new StaffOrderCounts(counts.PendingOrders, counts.ApprovedOrders, counts.ShippingOrders),
            new StaffReturnCounts(counts.CheckingReturns, counts.ProcessingReturns),
            new StaffRepairCounts(counts.CheckingRepairs, counts.InProgressRepairs, counts.ReadyForPickupRepairs),
            new StaffPaymentCounts(counts.PendingPayments), new StaffRefundCounts(counts.PendingRefunds));
    }
}
