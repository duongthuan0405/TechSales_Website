namespace ReportingModule.Application.UseCases.StaffWork.GetStaffWorkOverview;

internal sealed record GetStaffWorkOverview_UCOutput(StaffOrderCounts Orders, StaffReturnCounts Returns,
    StaffRepairCounts Repairs, StaffPaymentCounts Payments, StaffRefundCounts Refunds);

internal sealed record StaffOrderCounts(int Pending, int Approved, int Shipping);
internal sealed record StaffReturnCounts(int Checking, int Processing);
internal sealed record StaffRepairCounts(int Checking, int InProgress, int ReadyForPickup);
internal sealed record StaffPaymentCounts(int Pending);
internal sealed record StaffRefundCounts(int Pending);
