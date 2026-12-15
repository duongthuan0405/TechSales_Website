using AfterSaleModule.Domain.Entities;
using AfterSaleModule.Domain.Enums;
using AfterSaleModule.Domain.Exceptions;
using CommonModule.Domain.Exceptions;
using Xunit;

namespace ModuleContracts.Tests;

public sealed class FinishRepairItemDomainTests
{
    [Fact]
    public void Finishes_in_progress_item_and_preserves_quote_and_approval_data()
    {
        Guid ticketId = Guid.NewGuid();
        Guid itemId = Guid.NewGuid();
        Guid approverId = Guid.NewGuid();
        DateTimeOffset previousTime = new DateTimeOffset(2026, 1, 2, 3, 4, 0, TimeSpan.Zero);
        DateTimeOffset approvedAt = previousTime.AddMinutes(-10);
        DateTimeOffset finishedAt = previousTime.AddMinutes(5);
        RepairTicket ticket = CreateTicket(ticketId, itemId, RepairTicketItemStatus.IN_PROGRESS,
            "  Thay cụm nguồn  ", 125000, approvedAt, approverId, previousTime);

        RepairTicketItem result = ticket.FinishRepairItem(itemId, "  Đã thay cụm nguồn và kiểm tra hoạt động  ", finishedAt);

        Assert.Equal(RepairTicketItemStatus.READY_FOR_PICKUP, result.Status);
        Assert.Equal("Đã thay cụm nguồn và kiểm tra hoạt động", result.SolutionDescription);
        Assert.Equal(125000, result.TotalAmount);
        Assert.Equal(approvedAt, result.CustomerApprovedAt);
        Assert.Equal(approverId, result.CustomerApprovalRecordedBy);
        Assert.Equal(finishedAt, result.RepairFinishedAt);
        Assert.Null(result.DeliveredToCustomerAt);
        Assert.Equal(finishedAt, result.UpdatedAt);
        Assert.Equal(finishedAt, ticket.UpdatedAt);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Empty_work_description_is_rejected(string? solutionDescription)
    {
        Guid ticketId = Guid.NewGuid();
        Guid itemId = Guid.NewGuid();
        RepairTicket ticket = CreateTicket(ticketId, itemId, RepairTicketItemStatus.IN_PROGRESS,
            "Phương án báo giá", 25000, DateTimeOffset.UtcNow, Guid.NewGuid(), DateTimeOffset.UtcNow);

        DomainException exception = Assert.Throws<DomainException>(() =>
            ticket.FinishRepairItem(itemId, solutionDescription, DateTimeOffset.UtcNow));

        Assert.Equal(DomainExceptionCode.InvalidRepairFinish, exception.Code);
    }

    [Theory]
    [InlineData((int)RepairTicketItemStatus.CHECKING)]
    [InlineData((int)RepairTicketItemStatus.COMPLETED)]
    [InlineData((int)RepairTicketItemStatus.CANCELLED)]
    public void Status_other_than_in_progress_or_matching_ready_is_rejected(int statusValue)
    {
        Guid ticketId = Guid.NewGuid();
        Guid itemId = Guid.NewGuid();
        RepairTicketItemStatus status = (RepairTicketItemStatus)statusValue;
        RepairTicket ticket = CreateTicket(ticketId, itemId, status, "Phương án báo giá",
            25000, DateTimeOffset.UtcNow, Guid.NewGuid(), DateTimeOffset.UtcNow);

        DomainException exception = Assert.Throws<DomainException>(() =>
            ticket.FinishRepairItem(itemId, "Đã thay linh kiện", DateTimeOffset.UtcNow.AddMinutes(1)));

        Assert.Equal(DomainExceptionCode.RepairFinishConflict, exception.Code);
    }

    [Fact]
    public void Repeating_same_normalized_description_keeps_original_finish_timestamp()
    {
        Guid ticketId = Guid.NewGuid();
        Guid itemId = Guid.NewGuid();
        DateTimeOffset originalFinishedAt = new DateTimeOffset(2026, 1, 2, 3, 4, 0, TimeSpan.Zero);
        RepairTicket ticket = CreateTicket(ticketId, itemId, RepairTicketItemStatus.READY_FOR_PICKUP,
            "Đã sửa xong", 80000, originalFinishedAt.AddMinutes(-5), Guid.NewGuid(), originalFinishedAt,
            repairFinishedAt: originalFinishedAt);
        RepairTicketItem originalItem = ticket.Items.Single();

        RepairTicketItem result = ticket.FinishRepairItem(itemId, "  Đã sửa xong  ",
            originalFinishedAt.AddHours(2));

        Assert.Same(originalItem, result);
        Assert.Equal(originalFinishedAt, result.RepairFinishedAt);
        Assert.Equal(originalFinishedAt, result.UpdatedAt);
        Assert.Equal(originalFinishedAt, ticket.UpdatedAt);
    }

    [Fact]
    public void Different_description_after_finish_is_a_conflict()
    {
        Guid ticketId = Guid.NewGuid();
        Guid itemId = Guid.NewGuid();
        DateTimeOffset originalFinishedAt = DateTimeOffset.UtcNow;
        RepairTicket ticket = CreateTicket(ticketId, itemId, RepairTicketItemStatus.READY_FOR_PICKUP,
            "Đã sửa xong", 80000, originalFinishedAt.AddMinutes(-5), Guid.NewGuid(), originalFinishedAt,
            repairFinishedAt: originalFinishedAt);

        DomainException exception = Assert.Throws<DomainException>(() =>
            ticket.FinishRepairItem(itemId, "Nội dung khác", originalFinishedAt.AddHours(1)));

        Assert.Equal(DomainExceptionCode.RepairFinishConflict, exception.Code);
    }

    [Fact]
    public void Ready_item_without_finish_timestamp_is_not_treated_as_idempotently_finished()
    {
        Guid ticketId = Guid.NewGuid();
        Guid itemId = Guid.NewGuid();
        DateTimeOffset now = DateTimeOffset.UtcNow;
        RepairTicket ticket = CreateTicket(ticketId, itemId, RepairTicketItemStatus.READY_FOR_PICKUP,
            "Đã sửa xong", 80000, now.AddMinutes(-5), Guid.NewGuid(), now);

        DomainException exception = Assert.Throws<DomainException>(() =>
            ticket.FinishRepairItem(itemId, "Đã sửa xong", now.AddHours(1)));

        Assert.Equal(DomainExceptionCode.RepairFinishConflict, exception.Code);
    }

    private static RepairTicket CreateTicket(Guid ticketId, Guid itemId,
        RepairTicketItemStatus status, string? solutionDescription, long? totalAmount,
        DateTimeOffset? approvedAt, Guid? approvedBy, DateTimeOffset updatedAt,
        DateTimeOffset? repairFinishedAt = null)
    {
        RepairTicketItem item = RepairTicketItem.Restore(itemId, ticketId, Guid.NewGuid(), Guid.NewGuid(),
            "SERIAL-FINISH", status, "Không lên nguồn", "Có xước nhẹ", RepairType.REPAIR,
            "Hỏng nguồn", solutionDescription, totalAmount, approvedAt, approvedBy,
            repairFinishedAt, null, updatedAt);
        return RepairTicket.Restore(ticketId, Guid.NewGuid(), "Người mang máy", "0901234567",
            null, Guid.NewGuid(), null, updatedAt, updatedAt, null, new List<RepairTicketItem> { item });
    }
}
