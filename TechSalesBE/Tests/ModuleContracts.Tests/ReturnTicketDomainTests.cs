using AfterSaleModule.Domain.Constants;
using AfterSaleModule.Domain.Entities;
using AfterSaleModule.Domain.Enums;
using AfterSaleModule.Domain.Exceptions;
using AfterSaleModule.Domain.Rules;
using AfterSaleModule.Domain.ValueObjects;
using CommonModule.Domain.Exceptions;
using Xunit;

namespace ModuleContracts.Tests;

internal static class ReturnTicketTestData
{
    internal static readonly Guid OrderId = Guid.Parse("10000000-0000-0000-0000-000000000001");
    internal static readonly Guid CustomerId = Guid.Parse("20000000-0000-0000-0000-000000000001");
    internal static readonly Guid StaffId = Guid.Parse("30000000-0000-0000-0000-000000000001");
    internal static readonly DateTimeOffset Now = DateTimeOffset.Parse("2026-12-14T10:00:00+07:00");

    internal static List<ReturnIntakeUnit> Units(int count = 2)
    {
        return Enumerable.Range(1, count).Select(index => new ReturnIntakeUnit(OrderId, CustomerId,
            Guid.NewGuid(), $" SERIAL-{index} ", true, false, false)).ToList();
    }

    internal static ReturnTicket Create(List<ReturnIntakeUnit>? units = null)
    {
        return ReturnTicket.Create(OrderId, CustomerId, StaffId, " Hàng lỗi ",
            " Người đại diện ", " 0901234567 ", " Gọi trước ", units ?? Units(), Now);
    }

    internal static List<ReturnItemReview> AcceptAll(ReturnTicket ticket, long amount = 0)
    {
        return ticket.Items.Select(item => new ReturnItemReview(item.Id, ReturnItemDecision.ACCEPTED,
            " Đã kiểm tra ", ReturnStockDisposition.IN_STOCK, amount)).ToList();
    }
}

public sealed class ReturnTicketCreationTests
{
    [Fact]
    public void Creation_keeps_owner_separate_from_contact_and_starts_with_no_quote_or_side_effects()
    {
        ReturnTicket ticket = ReturnTicketTestData.Create();
        Assert.NotEqual(Guid.Empty, ticket.Id);
        Assert.Equal(ReturnTicketTestData.OrderId, ticket.OrderId);
        Assert.Equal(ReturnTicketTestData.CustomerId, ticket.CustomerId);
        Assert.Equal(ReturnTicketTestData.StaffId, ticket.CreatedBy);
        Assert.Equal("Người đại diện", ticket.ContactName);
        Assert.Equal("0901234567", ticket.ContactPhone);
        Assert.Equal("Gọi trước", ticket.ContactNote);
        Assert.Equal("Hàng lỗi", ticket.ReasonDescription);
        Assert.Equal(ReturnTicketStatus.CHECKING, ticket.Status);
        Assert.Equal(TimeSpan.Zero, ticket.CreatedAt.Offset);
        Assert.Equal(ticket.CreatedAt, ticket.UpdatedAt);
        Assert.Null(ticket.ReviewedAt);
        Assert.Null(ticket.CancelledAt);
        Assert.Null(ticket.CompletedAt);
        Assert.Null(ticket.ApprovedRefundAmount);
        Assert.False(ticket.ReadyForRefund);
        Assert.Equal(2, ticket.Items.Select(item => item.Id).Distinct().Count());
        Assert.All(ticket.Items, item =>
        {
            Assert.Equal(ticket.Id, item.ReturnTicketId);
            Assert.Equal(ReturnItemDecision.PENDING, item.Decision);
            Assert.Equal(item.SerialNumber.Trim(), item.SerialNumber);
            Assert.Null(item.RefundAmount);
            Assert.Null(item.StockDisposition);
            Assert.Null(item.InventoryProcessedAt);
            Assert.Null(item.ReturnedToCustomerAt);
            Assert.True(item.IsHeldByStore);
        });
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("\0")]
    public void Empty_contact_fields_are_rejected(string? value)
    {
        DomainException name = Assert.Throws<DomainException>(() => ReturnTicket.Create(
            ReturnTicketTestData.OrderId, ReturnTicketTestData.CustomerId, ReturnTicketTestData.StaffId,
            "Lỗi", value!, "0901234567", null, ReturnTicketTestData.Units(), ReturnTicketTestData.Now));
        Assert.Equal(DomainExceptionCode.InvalidReturnContact, name.Code);
        DomainException phone = Assert.Throws<DomainException>(() => ReturnTicket.Create(
            ReturnTicketTestData.OrderId, ReturnTicketTestData.CustomerId, ReturnTicketTestData.StaffId,
            "Lỗi", "Người liên hệ", value!, null, ReturnTicketTestData.Units(), ReturnTicketTestData.Now));
        Assert.Equal(DomainExceptionCode.InvalidReturnContact, phone.Code);
    }

    [Fact]
    public void Contact_limits_apply_after_trimming_and_do_not_invent_a_phone_format()
    {
        string name = new string('a', AfterSaleFieldLimits.ContactNameLength);
        string phone = new string('1', AfterSaleFieldLimits.ContactPhoneLength);
        ReturnTicket ticket = ReturnTicket.Create(ReturnTicketTestData.OrderId, ReturnTicketTestData.CustomerId,
            ReturnTicketTestData.StaffId, "Lỗi", " " + name + " ", " " + phone + " ",
            "   ", ReturnTicketTestData.Units(), ReturnTicketTestData.Now);
        Assert.Equal(name, ticket.ContactName);
        Assert.Equal(phone, ticket.ContactPhone);
        Assert.Null(ticket.ContactNote);
        Assert.False(ReturnTicketRules.ValidContactName(name + "a"));
        Assert.False(ReturnTicketRules.ValidContactPhone(phone + "1"));
    }

    [Theory]
    [InlineData("order")]
    [InlineData("customer")]
    [InlineData("staff")]
    public void Missing_identity_is_rejected(string field)
    {
        DomainException error = Assert.Throws<DomainException>(() => ReturnTicket.Create(
            field == "order" ? Guid.Empty : ReturnTicketTestData.OrderId,
            field == "customer" ? Guid.Empty : ReturnTicketTestData.CustomerId,
            field == "staff" ? Guid.Empty : ReturnTicketTestData.StaffId,
            "Lỗi", "Người liên hệ", "0901234567", null, ReturnTicketTestData.Units(), ReturnTicketTestData.Now));
        Assert.Equal(DomainExceptionCode.InvalidReturnIdentity, error.Code);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Reception_reason_is_required(string? reason)
    {
        DomainException error = Assert.Throws<DomainException>(() => ReturnTicket.Create(ReturnTicketTestData.OrderId,
            ReturnTicketTestData.CustomerId, ReturnTicketTestData.StaffId, reason!, "Người liên hệ", "0901234567",
            null, ReturnTicketTestData.Units(), ReturnTicketTestData.Now));
        Assert.Equal(DomainExceptionCode.InvalidReturnReason, error.Code);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Empty_or_missing_machine_lists_are_rejected(bool missing)
    {
        List<ReturnIntakeUnit> units = missing ? null! : new List<ReturnIntakeUnit>();
        DomainException error = Assert.Throws<DomainException>(() => ReturnTicket.Create(ReturnTicketTestData.OrderId,
            ReturnTicketTestData.CustomerId, ReturnTicketTestData.StaffId, "Lỗi", "Người liên hệ", "0901234567",
            null, units, ReturnTicketTestData.Now));
        Assert.Equal(DomainExceptionCode.InvalidReturnItems, error.Code);
    }

    [Theory]
    [InlineData("order")]
    [InlineData("customer")]
    public void All_units_must_belong_to_one_order_and_owner(string field)
    {
        List<ReturnIntakeUnit> units = ReturnTicketTestData.Units();
        units[1] = units[1] with
        {
            OrderId = field == "order" ? Guid.NewGuid() : units[1].OrderId,
            CustomerId = field == "customer" ? Guid.NewGuid() : units[1].CustomerId
        };
        DomainException error = Assert.Throws<DomainException>(() => ReturnTicketTestData.Create(units));
        Assert.Equal(DomainExceptionCode.ReturnOrderMismatch, error.Code);
    }

    [Theory]
    [InlineData("not-delivered")]
    [InlineData("held-by-return-or-repair")]
    [InlineData("already-returned-in-current-sale")]
    public void Ineligible_units_are_not_received(string reason)
    {
        List<ReturnIntakeUnit> units = ReturnTicketTestData.Units();
        units[1] = units[1] with
        {
            IsDelivered = reason != "not-delivered",
            IsHeld = reason == "held-by-return-or-repair",
            IsAlreadyReturned = reason == "already-returned-in-current-sale"
        };
        DomainException error = Assert.Throws<DomainException>(() => ReturnTicketTestData.Create(units));
        Assert.Equal(DomainExceptionCode.ReturnUnitUnavailable, error.Code);
    }

    [Fact]
    public void Duplicate_product_and_trimmed_serial_is_rejected_but_other_products_are_distinct()
    {
        List<ReturnIntakeUnit> units = ReturnTicketTestData.Units();
        units[1] = units[0] with { SerialNumber = units[0].SerialNumber.Trim() };
        DomainException error = Assert.Throws<DomainException>(() => ReturnTicketTestData.Create(units));
        Assert.Equal(DomainExceptionCode.InvalidReturnItems, error.Code);
        units[1] = units[1] with { ProductId = Guid.NewGuid() };
        Assert.Equal(2, ReturnTicketTestData.Create(units).Items.Count);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("bad\0serial")]
    public void Invalid_serial_is_rejected(string serial)
    {
        List<ReturnIntakeUnit> units = ReturnTicketTestData.Units();
        units[0] = units[0] with { SerialNumber = serial };
        Assert.Equal(DomainExceptionCode.InvalidReturnSerial,
            Assert.Throws<DomainException>(() => ReturnTicketTestData.Create(units)).Code);
    }

    [Fact]
    public void Serial_limit_and_case_sensitivity_match_the_existing_inventory_convention()
    {
        Assert.True(ReturnTicketRules.ValidSerial(new string('S', AfterSaleFieldLimits.SerialNumberLength)));
        Assert.False(ReturnTicketRules.ValidSerial(new string('S', AfterSaleFieldLimits.SerialNumberLength + 1)));
        List<ReturnIntakeUnit> units = ReturnTicketTestData.Units();
        units[0] = units[0] with { SerialNumber = "ABC" };
        units[1] = units[0] with { SerialNumber = "abc" };
        Assert.Equal(2, ReturnTicketTestData.Create(units).Items.Count);
    }

    [Fact]
    public void Item_collection_and_intake_collection_cannot_mutate_the_created_ticket()
    {
        List<ReturnIntakeUnit> units = ReturnTicketTestData.Units();
        ReturnTicket ticket = ReturnTicketTestData.Create(units);
        units.Clear();
        ticket.Items.Clear();
        Assert.Equal(2, ticket.Items.Count);
        Assert.All(ticket.Items, item => Assert.Equal(ReturnItemDecision.PENDING, item.Decision));
    }
}

public sealed class ReturnTicketReviewTests
{
    [Fact]
    public void Mixed_review_is_atomic_and_only_accepted_units_contribute_to_the_approved_amount()
    {
        ReturnTicket ticket = ReturnTicketTestData.Create();
        List<ReturnItemReview> reviews = ReturnTicketTestData.AcceptAll(ticket, 900000);
        reviews[1] = reviews[1] with { Decision = ReturnItemDecision.REJECTED,
            CheckingDescription = " Không đủ điều kiện ", StockDisposition = null, RefundAmount = 0 };
        ticket.Review(reviews, ReturnTicketTestData.StaffId, ReturnTicketTestData.Now.AddHours(1));
        Assert.Equal(ReturnTicketStatus.PROCESSING, ticket.Status);
        Assert.Equal(900000L, ticket.ApprovedRefundAmount);
        Assert.Equal(ReturnTicketTestData.StaffId, ticket.ReviewedBy);
        Assert.NotNull(ticket.ReviewedAt);
        Assert.Equal("Không đủ điều kiện", ticket.Items[1].CheckingDescription);
        Assert.False(ticket.ReadyForRefund);
        Assert.All(ticket.Items, item => Assert.True(item.IsHeldByStore));
    }

    [Theory]
    [InlineData("missing")]
    [InlineData("duplicate")]
    [InlineData("foreign")]
    [InlineData("empty")]
    public void Review_requires_every_item_once_and_leaves_all_items_unchanged_on_error(string kind)
    {
        ReturnTicket ticket = ReturnTicketTestData.Create();
        List<ReturnItemReview> reviews = ReturnTicketTestData.AcceptAll(ticket);
        if (kind == "missing")
        {
            reviews.RemoveAt(1);
        }
        if (kind == "duplicate")
        {
            reviews[1] = reviews[0];
        }
        if (kind == "foreign")
        {
            reviews[1] = reviews[1] with { ItemId = Guid.NewGuid() };
        }
        if (kind == "empty")
        {
            reviews.Clear();
        }
        Assert.Throws<DomainException>(() => ticket.Review(reviews, ReturnTicketTestData.StaffId, ReturnTicketTestData.Now));
        AssertUnreviewed(ticket);
    }

    [Theory]
    [InlineData("pending")]
    [InlineData("unknown-decision")]
    [InlineData("negative")]
    [InlineData("accepted-no-disposition")]
    [InlineData("unknown-disposition")]
    [InlineData("rejected-no-reason")]
    [InlineData("rejected-positive-amount")]
    [InlineData("rejected-with-disposition")]
    public void Invalid_last_review_does_not_partially_change_the_first_item(string kind)
    {
        ReturnTicket ticket = ReturnTicketTestData.Create();
        List<ReturnItemReview> reviews = ReturnTicketTestData.AcceptAll(ticket);
        ReturnItemReview last = reviews[1];
        reviews[1] = kind switch
        {
            "pending" => last with { Decision = ReturnItemDecision.PENDING },
            "unknown-decision" => last with { Decision = (ReturnItemDecision)99 },
            "negative" => last with { RefundAmount = -1 },
            "accepted-no-disposition" => last with { StockDisposition = null },
            "unknown-disposition" => last with { StockDisposition = (ReturnStockDisposition)99 },
            "rejected-no-reason" => last with { Decision = ReturnItemDecision.REJECTED, StockDisposition = null, CheckingDescription = " " },
            "rejected-positive-amount" => last with { Decision = ReturnItemDecision.REJECTED, StockDisposition = null, RefundAmount = 1 },
            _ => last with { Decision = ReturnItemDecision.REJECTED }
        };
        Assert.Throws<DomainException>(() => ticket.Review(reviews, ReturnTicketTestData.StaffId, ReturnTicketTestData.Now));
        AssertUnreviewed(ticket);
    }

    [Fact]
    public void Retrying_review_preserves_actor_timestamps_and_rejects_changes_to_locked_terms()
    {
        ReturnTicket ticket = ReturnTicketTestData.Create();
        List<ReturnItemReview> reviews = ReturnTicketTestData.AcceptAll(ticket, 100);
        ticket.Review(reviews, ReturnTicketTestData.StaffId, ReturnTicketTestData.Now.AddHours(1));
        DateTimeOffset? reviewedAt = ticket.ReviewedAt;
        DateTimeOffset updatedAt = ticket.UpdatedAt;
        ticket.Review(reviews.AsEnumerable().Reverse().ToList(), Guid.NewGuid(), ReturnTicketTestData.Now.AddDays(1));
        Assert.Equal(reviewedAt, ticket.ReviewedAt);
        Assert.Equal(ReturnTicketTestData.StaffId, ticket.ReviewedBy);
        Assert.Equal(updatedAt, ticket.UpdatedAt);
        reviews[1] = reviews[1] with { RefundAmount = 101 };
        Assert.Equal(DomainExceptionCode.ReturnReviewConflict,
            Assert.Throws<DomainException>(() => ticket.Review(reviews, Guid.NewGuid(), ReturnTicketTestData.Now)).Code);
        Assert.Equal(200L, ticket.ApprovedRefundAmount);
    }

    [Fact]
    public void Overflow_is_a_domain_error_and_does_not_commit_any_review()
    {
        ReturnTicket ticket = ReturnTicketTestData.Create();
        List<ReturnItemReview> reviews = ReturnTicketTestData.AcceptAll(ticket, long.MaxValue);
        DomainException error = Assert.Throws<DomainException>(() => ticket.Review(reviews,
            ReturnTicketTestData.StaffId, ReturnTicketTestData.Now));
        Assert.Equal(DomainExceptionCode.ReturnAmountOverflow, error.Code);
        AssertUnreviewed(ticket);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Missing_review_data_is_a_domain_error_without_partial_changes(bool nullEntry)
    {
        ReturnTicket ticket = ReturnTicketTestData.Create();
        List<ReturnItemReview> reviews = null!;
        if (nullEntry)
        {
            reviews = ReturnTicketTestData.AcceptAll(ticket);
            reviews[1] = null!;
        }
        Assert.Equal(DomainExceptionCode.InvalidReturnReview,
            Assert.Throws<DomainException>(() => ticket.Review(reviews, ReturnTicketTestData.StaffId, ReturnTicketTestData.Now)).Code);
        AssertUnreviewed(ticket);
    }

    [Theory]
    [InlineData("decision")]
    [InlineData("description")]
    [InlineData("disposition")]
    public void Review_retry_cannot_change_locked_non_monetary_terms(string field)
    {
        ReturnTicket ticket = ReturnTicketTestData.Create();
        List<ReturnItemReview> reviews = ReturnTicketTestData.AcceptAll(ticket);
        ticket.Review(reviews, ReturnTicketTestData.StaffId, ReturnTicketTestData.Now);
        ReturnItemReview first = reviews[0];
        reviews[0] = field switch
        {
            "decision" => first with { Decision = ReturnItemDecision.REJECTED, StockDisposition = null },
            "description" => first with { CheckingDescription = "Nội dung mới" },
            _ => first with { StockDisposition = ReturnStockDisposition.DAMAGED }
        };
        Assert.Equal(DomainExceptionCode.ReturnReviewConflict,
            Assert.Throws<DomainException>(() => ticket.Review(reviews, ReturnTicketTestData.StaffId, ReturnTicketTestData.Now)).Code);
        Assert.Equal(ReturnItemDecision.ACCEPTED, ticket.Items[0].Decision);
        Assert.Equal(ReturnStockDisposition.IN_STOCK, ticket.Items[0].StockDisposition);
        Assert.Equal("Đã kiểm tra", ticket.Items[0].CheckingDescription);
    }

    private static void AssertUnreviewed(ReturnTicket ticket)
    {
        Assert.Equal(ReturnTicketStatus.CHECKING, ticket.Status);
        Assert.Null(ticket.ReviewedAt);
        Assert.Null(ticket.ApprovedRefundAmount);
        Assert.All(ticket.Items, item => Assert.Equal(ReturnItemDecision.PENDING, item.Decision));
    }
}

public sealed class ReturnTicketLifecycleTests
{
    [Fact]
    public void Inventory_acknowledgments_are_per_item_and_retry_does_not_change_timestamps()
    {
        ReturnTicket ticket = ReturnTicketTestData.Create();
        List<ReturnItemReview> reviews = ReturnTicketTestData.AcceptAll(ticket);
        reviews[1] = reviews[1] with { StockDisposition = ReturnStockDisposition.DAMAGED };
        ticket.Review(reviews, ReturnTicketTestData.StaffId, ReturnTicketTestData.Now);
        Guid firstId = ticket.Items[0].Id;
        ticket.MarkInventoryProcessed(firstId, ReturnTicketTestData.Now.AddHours(1));
        Assert.False(ticket.ReadyForRefund);
        Assert.False(ticket.Items[0].IsHeldByStore);
        Assert.True(ticket.Items[1].IsHeldByStore);
        DateTimeOffset? firstProcessedAt = ticket.Items[0].InventoryProcessedAt;
        DateTimeOffset updatedAt = ticket.UpdatedAt;
        ticket.MarkInventoryProcessed(firstId, ReturnTicketTestData.Now.AddDays(1));
        Assert.Equal(firstProcessedAt, ticket.Items[0].InventoryProcessedAt);
        Assert.Equal(updatedAt, ticket.UpdatedAt);
        ticket.MarkInventoryProcessed(ticket.Items[1].Id, ReturnTicketTestData.Now.AddHours(2));
        Assert.True(ticket.ReadyForRefund);
    }

    [Fact]
    public void Rejected_items_cannot_be_processed_as_inventory_and_accepted_items_cannot_be_handed_back()
    {
        ReturnTicket ticket = ReturnTicketTestData.Create();
        List<ReturnItemReview> reviews = ReturnTicketTestData.AcceptAll(ticket);
        reviews[1] = reviews[1] with { Decision = ReturnItemDecision.REJECTED, StockDisposition = null };
        ticket.Review(reviews, ReturnTicketTestData.StaffId, ReturnTicketTestData.Now);
        Assert.Throws<DomainException>(() => ticket.MarkInventoryProcessed(ticket.Items[1].Id, ReturnTicketTestData.Now));
        Assert.Throws<DomainException>(() => ticket.DeliverRejectedItems(ticket.Items.Select(item => item.Id).ToList(), ReturnTicketTestData.Now));
        Assert.All(ticket.Items, item => Assert.Null(item.ReturnedToCustomerAt));
    }

    [Theory]
    [InlineData("empty")]
    [InlineData("duplicate")]
    [InlineData("foreign")]
    public void Invalid_handover_selection_does_not_deliver_any_item(string kind)
    {
        ReturnTicket ticket = ReturnTicketTestData.Create();
        List<ReturnItemReview> reviews = RejectAll(ticket);
        ticket.Review(reviews, ReturnTicketTestData.StaffId, ReturnTicketTestData.Now);
        List<Guid> ids = ticket.Items.Select(item => item.Id).ToList();
        if (kind == "empty")
        {
            ids.Clear();
        }
        if (kind == "duplicate")
        {
            ids[1] = ids[0];
        }
        if (kind == "foreign")
        {
            ids[1] = Guid.NewGuid();
        }
        Assert.Throws<DomainException>(() => ticket.DeliverRejectedItems(ids, ReturnTicketTestData.Now));
        Assert.All(ticket.Items, item => Assert.Null(item.ReturnedToCustomerAt));
    }

    [Fact]
    public void All_rejected_still_requires_processing_and_actual_handover_before_completion()
    {
        ReturnTicket ticket = ReturnTicketTestData.Create();
        ticket.Review(RejectAll(ticket), ReturnTicketTestData.StaffId, ReturnTicketTestData.Now);
        Assert.Equal(ReturnTicketStatus.PROCESSING, ticket.Status);
        Assert.Equal(0L, ticket.ApprovedRefundAmount);
        Assert.True(ticket.ReadyForRefund); // Goods data is finalized; a zero amount needs no Refund transaction.
        Assert.False(ticket.TryCompleteWithoutRefund(ReturnTicketTestData.Now));
        Guid firstId = ticket.Items[0].Id;
        ticket.DeliverRejectedItems(new List<Guid> { firstId }, ReturnTicketTestData.Now.AddHours(1));
        Assert.False(ticket.TryCompleteWithoutRefund(ReturnTicketTestData.Now));
        DateTimeOffset? handedOverAt = ticket.Items[0].ReturnedToCustomerAt;
        ticket.DeliverRejectedItems(new List<Guid> { firstId }, ReturnTicketTestData.Now.AddDays(1));
        Assert.Equal(handedOverAt, ticket.Items[0].ReturnedToCustomerAt);
        ticket.DeliverRejectedItems(new List<Guid> { ticket.Items[1].Id }, ReturnTicketTestData.Now.AddHours(2));
        Assert.True(ticket.TryCompleteWithoutRefund(ReturnTicketTestData.Now.AddHours(3)));
        Assert.Equal(ReturnTicketStatus.COMPLETED, ticket.Status);
    }

    [Fact]
    public void Positive_approved_amount_cannot_complete_even_when_all_goods_are_settled()
    {
        ReturnTicket ticket = ReturnTicketTestData.Create();
        ticket.Review(ReturnTicketTestData.AcceptAll(ticket, 900000), ReturnTicketTestData.StaffId, ReturnTicketTestData.Now);
        foreach (ReturnTicketItem item in ticket.Items)
        {
            ticket.MarkInventoryProcessed(item.Id, ReturnTicketTestData.Now.AddHours(1));
        }
        Assert.True(ticket.ReadyForRefund);
        Assert.False(ticket.TryCompleteWithoutRefund(ReturnTicketTestData.Now.AddHours(2)));
        Assert.Equal(ReturnTicketStatus.PROCESSING, ticket.Status);
        Assert.Null(ticket.CompletedAt);
    }

    [Fact]
    public void Free_accepted_and_rejected_items_require_both_inventory_and_handover_then_complete_once()
    {
        ReturnTicket ticket = ReturnTicketTestData.Create();
        List<ReturnItemReview> reviews = ReturnTicketTestData.AcceptAll(ticket);
        reviews[1] = reviews[1] with { Decision = ReturnItemDecision.REJECTED, StockDisposition = null };
        ticket.Review(reviews, ReturnTicketTestData.StaffId, ReturnTicketTestData.Now);
        ticket.MarkInventoryProcessed(ticket.Items[0].Id, ReturnTicketTestData.Now.AddHours(1));
        Assert.True(ticket.ReadyForRefund);
        Assert.False(ticket.TryCompleteWithoutRefund(ReturnTicketTestData.Now));
        ticket.DeliverRejectedItems(new List<Guid> { ticket.Items[1].Id }, ReturnTicketTestData.Now.AddHours(2));
        Assert.True(ticket.TryCompleteWithoutRefund(ReturnTicketTestData.Now.AddHours(3)));
        DateTimeOffset? completedAt = ticket.CompletedAt;
        DateTimeOffset updatedAt = ticket.UpdatedAt;
        Assert.True(ticket.TryCompleteWithoutRefund(ReturnTicketTestData.Now.AddDays(1)));
        ticket.MarkInventoryProcessed(ticket.Items[0].Id, ReturnTicketTestData.Now.AddDays(1));
        ticket.DeliverRejectedItems(new List<Guid> { ticket.Items[1].Id }, ReturnTicketTestData.Now.AddDays(1));
        Assert.Equal(completedAt, ticket.CompletedAt);
        Assert.Equal(updatedAt, ticket.UpdatedAt);
    }

    [Fact]
    public void Cancellation_requires_physical_return_and_preserves_audit_information_on_retry()
    {
        ReturnTicket ticket = ReturnTicketTestData.Create();
        Assert.Equal(DomainExceptionCode.ReturnHandoverRequired, Assert.Throws<DomainException>(() =>
            ticket.Cancel("Khách đổi ý", ReturnTicketTestData.StaffId, false, ReturnTicketTestData.Now)).Code);
        Assert.Equal(ReturnTicketStatus.CHECKING, ticket.Status);
        ticket.Cancel(" Khách đổi ý ", ReturnTicketTestData.StaffId, true, ReturnTicketTestData.Now.AddHours(1));
        Assert.Equal(ReturnTicketStatus.CANCELLED, ticket.Status);
        Assert.Equal("Khách đổi ý", ticket.CancellationReason);
        Assert.Equal(ReturnTicketTestData.StaffId, ticket.CancelledBy);
        Assert.False(ticket.ReadyForRefund);
        Assert.All(ticket.Items, item =>
        {
            Assert.NotNull(item.ReturnedToCustomerAt);
            Assert.False(item.IsHeldByStore);
        });
        DateTimeOffset? cancelledAt = ticket.CancelledAt;
        ticket.Cancel("Khách đổi ý", Guid.NewGuid(), true, ReturnTicketTestData.Now.AddDays(1));
        Assert.Equal(cancelledAt, ticket.CancelledAt);
        Assert.Equal(cancelledAt, ticket.UpdatedAt);
        Assert.Equal(ReturnTicketTestData.StaffId, ticket.CancelledBy);
        Assert.Equal(DomainExceptionCode.ReturnCancellationConflict, Assert.Throws<DomainException>(() =>
            ticket.Cancel("Đổi lý do", Guid.NewGuid(), true, ReturnTicketTestData.Now)).Code);
    }

    [Fact]
    public void Reviewed_ticket_cannot_be_cancelled_to_remove_approved_refund()
    {
        ReturnTicket ticket = ReturnTicketTestData.Create();
        ticket.Review(ReturnTicketTestData.AcceptAll(ticket, 100), ReturnTicketTestData.StaffId, ReturnTicketTestData.Now);
        Assert.Throws<DomainException>(() => ticket.Cancel("Khách đổi ý", ReturnTicketTestData.StaffId, true, ReturnTicketTestData.Now));
        Assert.Equal(ReturnTicketStatus.PROCESSING, ticket.Status);
        Assert.Equal(200L, ticket.ApprovedRefundAmount);
        Assert.Null(ticket.CancelledAt);
    }

    [Theory]
    [InlineData("inventory")]
    [InlineData("handover")]
    [InlineData("complete")]
    public void Checking_and_cancelled_tickets_cannot_skip_the_workflow(string operation)
    {
        ReturnTicket ticket = ReturnTicketTestData.Create();
        Action action = operation switch
        {
            "inventory" => () => ticket.MarkInventoryProcessed(ticket.Items[0].Id, ReturnTicketTestData.Now),
            "handover" => () => ticket.DeliverRejectedItems(new List<Guid> { ticket.Items[0].Id }, ReturnTicketTestData.Now),
            _ => () => ticket.TryCompleteWithoutRefund(ReturnTicketTestData.Now)
        };
        Assert.Throws<DomainException>(action);
        ticket.Cancel("Khách đổi ý", ReturnTicketTestData.StaffId, true, ReturnTicketTestData.Now);
        Assert.Throws<DomainException>(action);
        Assert.Throws<DomainException>(() => ticket.Review(ReturnTicketTestData.AcceptAll(ticket),
            ReturnTicketTestData.StaffId, ReturnTicketTestData.Now));
    }

    [Fact]
    public void Pending_collection_is_not_interpreted_as_a_zero_refund()
    {
        Assert.Null(ReturnTicketBillingRules.GetApprovedRefundAmount(new List<ReturnTicketItem>()));
        Assert.Null(ReturnTicketTestData.Create().ApprovedRefundAmount);
    }

    private static List<ReturnItemReview> RejectAll(ReturnTicket ticket)
    {
        return ticket.Items.Select(item => new ReturnItemReview(item.Id, ReturnItemDecision.REJECTED,
            "Không đủ điều kiện", null, 0)).ToList();
    }
}
