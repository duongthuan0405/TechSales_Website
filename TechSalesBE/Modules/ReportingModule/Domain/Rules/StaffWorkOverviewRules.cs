using CommonModule.Domain.Exceptions;
using ReportingModule.Domain.Exceptions;
using ReportingModule.Domain.ValueObjects;

namespace ReportingModule.Domain.Rules;

internal static class StaffWorkOverviewRules
{
    internal static void EnsureValid(StaffWorkCounts? counts)
    {
        if (counts == null || counts.PendingOrders < 0 || counts.ApprovedOrders < 0
            || counts.ShippingOrders < 0 || counts.CheckingReturns < 0 || counts.ProcessingReturns < 0
            || counts.CheckingRepairs < 0 || counts.InProgressRepairs < 0 || counts.ReadyForPickupRepairs < 0
            || counts.PendingPayments < 0 || counts.PendingRefunds < 0)
        {
            throw new DomainException(DomainExceptionCode.InvalidStaffWorkSourceData,
                DomainExceptionMessage.InvalidStaffWorkSourceData);
        }
    }
}
