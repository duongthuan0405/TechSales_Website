using AfterSaleModule.Domain.Entities;
using AfterSaleModule.Domain.Enums;
using AfterSaleModule.Domain.Exceptions;
using CommonModule.Domain.Exceptions;
using Xunit;

namespace ModuleContracts.Tests;

public sealed class ApproveRepairQuoteDomainTests
{
    [Fact]
    public void Negative_quote_amount_cannot_be_approved()
    {
        Guid ticketId = Guid.NewGuid();
        Guid itemId = Guid.NewGuid();
        RepairTicket ticket = CreateTicket(ticketId, itemId, RepairTicketItemStatus.CHECKING,
            RepairType.REPAIR, "Kiểm tra xong", "Thay linh kiện", -1, null, null);

        DomainException exception = Assert.Throws<DomainException>(() =>
            ticket.ApproveQuote(itemId, Guid.NewGuid(), DateTimeOffset.UtcNow));

        Assert.Equal(DomainExceptionCode.RepairQuoteNotReady, exception.Code);
    }

    [Fact]
    public void Repeated_approval_after_repair_started_keeps_original_audit_values()
    {
        Guid ticketId = Guid.NewGuid();
        Guid itemId = Guid.NewGuid();
        Guid firstActor = Guid.NewGuid();
        DateTimeOffset originalApprovalTime = new DateTimeOffset(2026, 1, 2, 3, 4, 5, TimeSpan.Zero);
        DateTimeOffset originalTicketUpdatedAt = new DateTimeOffset(2026, 1, 2, 3, 4, 0, TimeSpan.Zero);
        RepairTicket ticket = CreateTicket(ticketId, itemId, RepairTicketItemStatus.IN_PROGRESS,
            RepairType.REPAIR, "Kiểm tra xong", "Thay linh kiện", 25000,
            originalApprovalTime, firstActor, originalTicketUpdatedAt);

        RepairTicketItem result = ticket.ApproveQuote(itemId, Guid.NewGuid(), DateTimeOffset.UtcNow);

        Assert.Equal(originalApprovalTime, result.CustomerApprovedAt);
        Assert.Equal(firstActor, result.CustomerApprovalRecordedBy);
        Assert.Equal(RepairTicketItemStatus.IN_PROGRESS, result.Status);
        Assert.Equal(originalTicketUpdatedAt, ticket.UpdatedAt);
    }

    private static RepairTicket CreateTicket(Guid ticketId, Guid itemId, RepairTicketItemStatus status,
        RepairType? repairType, string? checkingResult, string? solutionDescription, long? totalAmount,
        DateTimeOffset? approvedAt, Guid? approvedBy, DateTimeOffset? ticketUpdatedAt = null)
    {
        DateTimeOffset now = ticketUpdatedAt ?? DateTimeOffset.UtcNow;
        RepairTicketItem item = RepairTicketItem.Restore(itemId, ticketId, Guid.NewGuid(), Guid.NewGuid(),
            "SERIAL-APPROVAL", status, "Máy không lên nguồn", "Có xước nhẹ", repairType,
            checkingResult, solutionDescription, totalAmount, approvedAt, approvedBy, null, null, now);
        return RepairTicket.Restore(ticketId, Guid.NewGuid(), "Người mang máy", "0901234567",
            null, Guid.NewGuid(), null, now, now, null, new List<RepairTicketItem> { item });
    }
}
