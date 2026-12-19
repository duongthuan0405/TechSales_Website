namespace ReportingModule.Domain.ValueObjects;

public sealed record StaffWorkCounts(int PendingOrders, int ApprovedOrders, int ShippingOrders,
    int CheckingReturns, int ProcessingReturns, int CheckingRepairs, int InProgressRepairs,
    int ReadyForPickupRepairs, int PendingPayments, int PendingRefunds);
