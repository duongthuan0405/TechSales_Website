using AfterSaleModule.Domain.Enums;
using AfterSaleModule.Domain.Rules;
using AfterSaleModule.Domain.ValueObjects;
using Xunit;

namespace ModuleContracts.Tests;

public sealed class RepairTicketBillingRulesTests
{
    [Theory]
    [InlineData("WARRANTY", 100)]
    [InlineData("REPAIR", 0)]
    public void Fee_must_match_repair_type(string type, long amount)
    {
        RepairBillingItem item = ApprovedItem(amount) with { RepairType = Enum.Parse<RepairType>(type) };
        RepairBillingAssessment assessment = RepairTicketBillingRules.Assess(new List<RepairBillingItem> { item });
        Assert.Contains(RepairBillingReasonCode.FeeTypeMismatch, assessment.Reasons);
        Assert.Null(assessment.AmountPayable);
        Assert.False(RepairTicketRules.ValidReviewInput(type, "Checked", "Repair", amount));
    }

    [Fact]
    public void Paid_bill_waits_until_every_machine_is_finished()
    {
        RepairBillingItem ready = ApprovedItem(100);
        RepairBillingItem unfinished = ApprovedItem(0) with { Status = RepairTicketItemStatus.IN_PROGRESS, RepairFinishedAt = null };
        RepairBillingAssessment assessment = RepairTicketBillingRules.Assess(new List<RepairBillingItem> { ready, unfinished });
        Assert.Null(assessment.AmountPayable);
        Assert.Contains(RepairBillingReasonCode.RepairNotFinished, assessment.Reasons);
        RepairBillingAssessment finished = RepairTicketBillingRules.Assess(new List<RepairBillingItem>
        {
            ready, unfinished with { Status = RepairTicketItemStatus.READY_FOR_PICKUP, RepairFinishedAt = DateTimeOffset.UtcNow }
        });
        Assert.True(finished.ReadyToPay);
        Assert.Equal(100, finished.AmountPayable);
    }

    [Fact]
    public void Empty_ticket_is_not_ready_to_pay()
    {
        RepairBillingAssessment emptyAssessment = RepairTicketBillingRules.Assess(
            new List<RepairBillingItem>());
        RepairBillingAssessment nullAssessment = RepairTicketBillingRules.Assess(null);

        Assert.Null(emptyAssessment.AmountPayable);
        Assert.False(emptyAssessment.ReadyToPay);
        Assert.Contains(RepairBillingReasonCode.NoItems, emptyAssessment.Reasons);
        Assert.Null(nullAssessment.AmountPayable);
        Assert.False(nullAssessment.ReadyToPay);
        Assert.Contains(RepairBillingReasonCode.NoItems, nullAssessment.Reasons);
        Assert.Null(RepairTicketBillingRules.GetTotalAmount(new List<RepairBillingItem>()));
        Assert.Null(RepairTicketBillingRules.GetTotalAmount(null));
    }

    [Theory]
    [InlineData(null, (int)RepairBillingReasonCode.AmountNotFinalized)]
    [InlineData(-1L, (int)RepairBillingReasonCode.NegativeAmount)]
    public void Missing_or_negative_amount_makes_item_invalid(long? amount,
        int expectedReasonValue)
    {
        RepairBillingReasonCode expectedReason = (RepairBillingReasonCode)expectedReasonValue;
        RepairBillingItem item = ApprovedItem(amount);
        RepairBillingAssessment assessment = RepairTicketBillingRules.Assess(
            new List<RepairBillingItem> { item });

        Assert.Null(assessment.AmountPayable);
        Assert.False(assessment.ReadyToPay);
        Assert.False(Assert.Single(assessment.Items).IsValid);
        Assert.Contains(expectedReason, assessment.Items[0].Reasons);
        Assert.Null(RepairTicketBillingRules.GetTotalAmount(new List<RepairBillingItem> { item }));
    }

    [Fact]
    public void Missing_repair_type_makes_item_invalid()
    {
        RepairBillingItem item = ApprovedItem(100) with { RepairType = null };
        RepairBillingAssessment assessment = RepairTicketBillingRules.Assess(
            new List<RepairBillingItem> { item });

        AssertItemInvalidFor(assessment, RepairBillingReasonCode.InvalidRepairType);
    }

    [Fact]
    public void Missing_checking_result_makes_item_invalid()
    {
        RepairBillingItem item = ApprovedItem(100) with { CheckingResult = "  " };
        RepairBillingAssessment assessment = RepairTicketBillingRules.Assess(
            new List<RepairBillingItem> { item });

        AssertItemInvalidFor(assessment, RepairBillingReasonCode.CheckingResultMissing);
    }

    [Fact]
    public void Missing_solution_description_makes_item_invalid()
    {
        RepairBillingItem item = ApprovedItem(100) with { SolutionDescription = null };
        RepairBillingAssessment assessment = RepairTicketBillingRules.Assess(
            new List<RepairBillingItem> { item });

        AssertItemInvalidFor(assessment, RepairBillingReasonCode.SolutionDescriptionMissing);
    }

    [Fact]
    public void Missing_customer_approval_time_makes_item_invalid()
    {
        RepairBillingItem item = ApprovedItem(100) with { CustomerApprovedAt = null };
        RepairBillingAssessment assessment = RepairTicketBillingRules.Assess(
            new List<RepairBillingItem> { item });

        AssertItemInvalidFor(assessment, RepairBillingReasonCode.CustomerApprovalMissing);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Missing_or_empty_approval_actor_makes_item_invalid(bool hasActorId)
    {
        Guid? invalidActorId = hasActorId ? Guid.Empty : null;
        RepairBillingItem item = ApprovedItem(100) with
        {
            CustomerApprovalRecordedBy = invalidActorId
        };
        RepairBillingAssessment assessment = RepairTicketBillingRules.Assess(
            new List<RepairBillingItem> { item });

        AssertItemInvalidFor(assessment, RepairBillingReasonCode.CustomerApprovalActorMissing);
    }

    [Fact]
    public void Valid_cancelled_item_has_zero_fee_without_approval_or_delivery_requirement()
    {
        RepairBillingItem cancelledItem = new RepairBillingItem(
            RepairTicketItemStatus.CANCELLED, null, null, null, 0, null, null, null,
            Guid.NewGuid());
        RepairBillingAssessment assessment = RepairTicketBillingRules.Assess(
            new List<RepairBillingItem> { cancelledItem });

        Assert.Equal(0, assessment.AmountPayable);
        Assert.False(assessment.ReadyToPay);
        Assert.True(Assert.Single(assessment.Items).IsValid);
        Assert.Equal(cancelledItem.ItemId, assessment.Items[0].ItemId);
    }

    [Fact]
    public void Cancelled_item_with_fee_approval_or_repair_timestamp_is_invalid()
    {
        DateTimeOffset now = DateTimeOffset.UtcNow;
        List<RepairBillingItem> invalidItems = new List<RepairBillingItem>
        {
            new RepairBillingItem(RepairTicketItemStatus.CANCELLED, null, null, null,
                1, null, null, null),
            new RepairBillingItem(RepairTicketItemStatus.CANCELLED, null, null, null,
                0, now, Guid.NewGuid(), null),
            new RepairBillingItem(RepairTicketItemStatus.CANCELLED, null, null, null,
                0, null, Guid.NewGuid(), null),
            new RepairBillingItem(RepairTicketItemStatus.CANCELLED, null, null, null,
                0, null, null, now)
        };
        RepairBillingAssessment assessment = RepairTicketBillingRules.Assess(invalidItems);

        Assert.Null(assessment.AmountPayable);
        Assert.False(assessment.ReadyToPay);
        Assert.All(assessment.Items, item =>
        {
            Assert.False(item.IsValid);
            Assert.Contains(RepairBillingReasonCode.InvalidCancelledItem, item.Reasons);
        });
    }

    [Fact]
    public void Positive_fees_with_approved_quotes_are_ready_to_pay()
    {
        List<RepairBillingItem> items = new List<RepairBillingItem>
        {
            ApprovedItem(125),
            ApprovedItem(75)
        };
        RepairBillingAssessment assessment = RepairTicketBillingRules.Assess(items);

        Assert.Equal(200, assessment.AmountPayable);
        Assert.True(assessment.ReadyToPay);
        Assert.All(assessment.Items, item => Assert.True(item.IsValid));
        Assert.Empty(assessment.Reasons);
        Assert.Equal(200, RepairTicketBillingRules.GetTotalAmount(items));
    }

    [Fact]
    public void All_valid_zero_fees_are_free_and_not_ready_to_pay()
    {
        List<RepairBillingItem> items = new List<RepairBillingItem> { ApprovedItem(0) };
        RepairBillingAssessment assessment = RepairTicketBillingRules.Assess(items);

        Assert.Equal(0, assessment.AmountPayable);
        Assert.False(assessment.ReadyToPay);
        Assert.True(Assert.Single(assessment.Items).IsValid);
        Assert.Empty(assessment.Reasons);
        Assert.Equal(0, RepairTicketBillingRules.GetTotalAmount(items));
    }

    [Fact]
    public void Overflow_returns_not_ready_assessment_instead_of_throwing()
    {
        List<RepairBillingItem> items = new List<RepairBillingItem>
        {
            ApprovedItem(long.MaxValue),
            ApprovedItem(1)
        };
        RepairBillingAssessment assessment = RepairTicketBillingRules.Assess(items);

        Assert.Null(assessment.AmountPayable);
        Assert.False(assessment.ReadyToPay);
        Assert.All(assessment.Items, item => Assert.True(item.IsValid));
        Assert.Contains(RepairBillingReasonCode.TotalOverflow, assessment.Reasons);
        Assert.Null(RepairTicketBillingRules.GetTotalAmount(items));
    }

    [Fact]
    public void One_invalid_item_makes_whole_ticket_not_payable_and_keeps_item_reasons()
    {
        Guid invalidItemId = Guid.NewGuid();
        RepairBillingItem validItem = ApprovedItem(125);
        RepairBillingItem invalidItem = ApprovedItem(0) with
        {
            ItemId = invalidItemId,
            CustomerApprovedAt = null
        };
        RepairBillingAssessment assessment = RepairTicketBillingRules.Assess(
            new List<RepairBillingItem> { validItem, invalidItem });

        Assert.Null(assessment.AmountPayable);
        Assert.False(assessment.ReadyToPay);
        Assert.Equal(2, assessment.Items.Count);
        Assert.True(assessment.Items[0].IsValid);
        Assert.Equal(validItem.ItemId, assessment.Items[0].ItemId);
        Assert.False(assessment.Items[1].IsValid);
        Assert.Equal(invalidItemId, assessment.Items[1].ItemId);
        Assert.Contains(RepairBillingReasonCode.CustomerApprovalMissing,
            assessment.Items[1].Reasons);
        Assert.Contains(RepairBillingReasonCode.CustomerApprovalMissing, assessment.Reasons);
    }

    private static void AssertItemInvalidFor(RepairBillingAssessment assessment,
        RepairBillingReasonCode expectedReason)
    {
        Assert.Null(assessment.AmountPayable);
        Assert.False(assessment.ReadyToPay);
        Assert.False(Assert.Single(assessment.Items).IsValid);
        Assert.Contains(expectedReason, assessment.Items[0].Reasons);
        Assert.Contains(expectedReason, assessment.Reasons);
    }

    private static RepairBillingItem ApprovedItem(long? amount)
    {
        return new RepairBillingItem(
            RepairTicketItemStatus.READY_FOR_PICKUP,
            amount == 0 ? RepairType.WARRANTY : RepairType.REPAIR,
            "Đã kiểm tra thiết bị",
            "Thay linh kiện bị lỗi",
            amount,
            DateTimeOffset.UtcNow,
            Guid.NewGuid(),
            DateTimeOffset.UtcNow,
            Guid.NewGuid());
    }
}
