using AfterSaleModule.Domain.Enums;
using AfterSaleModule.Domain.Rules;
using AfterSaleModule.Domain.ValueObjects;
using Xunit;

namespace ModuleContracts.Tests;

public sealed class RepairTicketBillingRulesTests
{
    [Fact]
    public void Returns_null_when_ticket_has_no_items()
    {
        Assert.Null(RepairTicketBillingRules.GetTotalAmount(new List<RepairBillingItem>()));
        Assert.Null(RepairTicketBillingRules.GetTotalAmount(null));
    }

    [Theory]
    [InlineData(null)]
    [InlineData(-1L)]
    public void Returns_null_when_a_fee_is_not_finalized_or_is_negative(long? amount)
    {
        RepairBillingItem item = ApprovedItem(amount);

        Assert.Null(RepairTicketBillingRules.GetTotalAmount(new List<RepairBillingItem> { item }));
    }

    [Fact]
    public void Returns_null_when_non_cancelled_item_has_not_been_approved()
    {
        RepairBillingItem item = ApprovedItem(100);
        RepairBillingItem unapprovedItem = item with { CustomerApprovedAt = null };

        Assert.Null(RepairTicketBillingRules.GetTotalAmount(new List<RepairBillingItem> { unapprovedItem }));
    }

    [Fact]
    public void Returns_null_when_quote_details_are_incomplete()
    {
        RepairBillingItem item = ApprovedItem(100) with { SolutionDescription = " " };

        Assert.Null(RepairTicketBillingRules.GetTotalAmount(new List<RepairBillingItem> { item }));
    }

    [Fact]
    public void Sums_approved_quotes_and_valid_free_cancelled_items()
    {
        List<RepairBillingItem> items = new List<RepairBillingItem>
        {
            ApprovedItem(125),
            ApprovedItem(0),
            new RepairBillingItem(RepairTicketItemStatus.CANCELLED, null, null, null, 0, null, null, null)
        };

        Assert.Equal(125, RepairTicketBillingRules.GetTotalAmount(items));
    }

    [Fact]
    public void Returns_null_when_cancelled_item_has_positive_fee_or_approval()
    {
        RepairBillingItem cancelledWithFee = new RepairBillingItem(
            RepairTicketItemStatus.CANCELLED, null, null, null, 1, null, null, null);
        RepairBillingItem cancelledAfterApproval = new RepairBillingItem(
            RepairTicketItemStatus.CANCELLED, null, null, null, 0, DateTimeOffset.UtcNow, Guid.NewGuid(), null);
        RepairBillingItem cancelledWithApprovalActor = new RepairBillingItem(
            RepairTicketItemStatus.CANCELLED, null, null, null, 0, null, Guid.NewGuid(), null);
        RepairBillingItem cancelledAfterRepairStarted = new RepairBillingItem(
            RepairTicketItemStatus.CANCELLED, null, null, null, 0, null, null, DateTimeOffset.UtcNow);

        Assert.Null(RepairTicketBillingRules.GetTotalAmount(new List<RepairBillingItem> { cancelledWithFee }));
        Assert.Null(RepairTicketBillingRules.GetTotalAmount(new List<RepairBillingItem> { cancelledAfterApproval }));
        Assert.Null(RepairTicketBillingRules.GetTotalAmount(new List<RepairBillingItem> { cancelledWithApprovalActor }));
        Assert.Null(RepairTicketBillingRules.GetTotalAmount(new List<RepairBillingItem> { cancelledAfterRepairStarted }));
    }

    [Fact]
    public void Checked_sum_rejects_overflow()
    {
        List<RepairBillingItem> items = new List<RepairBillingItem>
        {
            ApprovedItem(long.MaxValue),
            ApprovedItem(1)
        };

        Assert.Throws<OverflowException>(() => RepairTicketBillingRules.GetTotalAmount(items));
    }

    private static RepairBillingItem ApprovedItem(long? amount)
    {
        return new RepairBillingItem(
            RepairTicketItemStatus.CHECKING,
            RepairType.REPAIR,
            "Đã kiểm tra thiết bị",
            "Thay linh kiện bị lỗi",
            amount,
            DateTimeOffset.UtcNow,
            Guid.NewGuid(),
            null);
    }
}
