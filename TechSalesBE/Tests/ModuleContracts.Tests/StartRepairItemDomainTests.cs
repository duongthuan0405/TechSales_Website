using AfterSaleModule.Domain.Entities;
using AfterSaleModule.Domain.Enums;
using AfterSaleModule.Domain.Exceptions;
using CommonModule.Domain.Exceptions;
using Xunit;

namespace ModuleContracts.Tests;

public sealed class StartRepairItemDomainTests
{
    [Fact]
    public void Starts_checking_item_with_approved_valid_quote()
    {
        Guid ticketId = Guid.NewGuid();
        Guid itemId = Guid.NewGuid();
        DateTimeOffset previousTime = new DateTimeOffset(2026, 1, 2, 3, 4, 0, TimeSpan.Zero);
        DateTimeOffset approvalTime = previousTime.AddMinutes(1);
        DateTimeOffset startedAt = previousTime.AddMinutes(2);
        RepairTicket ticket = CreateTicket(ticketId, itemId, RepairTicketItemStatus.CHECKING,
            RepairType.WARRANTY, "Đủ điều kiện bảo hành", "Sửa miễn phí", 0,
            approvalTime, Guid.NewGuid(), previousTime);

        RepairTicketItem result = ticket.StartRepairItem(itemId, startedAt);

        Assert.Equal(RepairTicketItemStatus.IN_PROGRESS, result.Status);
        Assert.Equal(startedAt, result.UpdatedAt);
        Assert.Equal(startedAt, ticket.UpdatedAt);
        Assert.Equal(RepairType.WARRANTY, result.RepairType);
        Assert.Equal("Đủ điều kiện bảo hành", result.CheckingResult);
        Assert.Equal("Sửa miễn phí", result.SolutionDescription);
        Assert.Equal(0, result.TotalAmount);
        Assert.Equal(approvalTime, result.CustomerApprovedAt);
        Assert.Null(result.RepairFinishedAt);
        Assert.Null(result.DeliveredToCustomerAt);
    }

    [Fact]
    public void Free_quote_without_customer_approval_cannot_start()
    {
        Guid ticketId = Guid.NewGuid();
        Guid itemId = Guid.NewGuid();
        RepairTicket ticket = CreateTicket(ticketId, itemId, RepairTicketItemStatus.CHECKING,
            RepairType.WARRANTY, "Đủ điều kiện bảo hành", "Sửa miễn phí", 0,
            null, null, DateTimeOffset.UtcNow);

        DomainException exception = Assert.Throws<DomainException>(() =>
            ticket.StartRepairItem(itemId, DateTimeOffset.UtcNow));

        Assert.Equal(DomainExceptionCode.RepairStartConflict, exception.Code);
    }

    [Fact]
    public void Missing_quote_cannot_start_even_if_an_approval_timestamp_exists()
    {
        Guid ticketId = Guid.NewGuid();
        Guid itemId = Guid.NewGuid();
        RepairTicket ticket = CreateTicket(ticketId, itemId, RepairTicketItemStatus.CHECKING,
            null, null, null, null, DateTimeOffset.UtcNow, Guid.NewGuid(), DateTimeOffset.UtcNow);

        DomainException exception = Assert.Throws<DomainException>(() =>
            ticket.StartRepairItem(itemId, DateTimeOffset.UtcNow));

        Assert.Equal(DomainExceptionCode.RepairQuoteNotReady, exception.Code);
    }

    [Fact]
    public void Invalid_quote_amount_cannot_start()
    {
        Guid ticketId = Guid.NewGuid();
        Guid itemId = Guid.NewGuid();
        RepairTicket ticket = CreateTicket(ticketId, itemId, RepairTicketItemStatus.CHECKING,
            RepairType.REPAIR, "Hỏng nguồn", "Thay nguồn", -1,
            DateTimeOffset.UtcNow, Guid.NewGuid(), DateTimeOffset.UtcNow);

        DomainException exception = Assert.Throws<DomainException>(() =>
            ticket.StartRepairItem(itemId, DateTimeOffset.UtcNow));

        Assert.Equal(DomainExceptionCode.RepairQuoteNotReady, exception.Code);
    }

    [Theory]
    [InlineData((int)RepairTicketItemStatus.READY_FOR_PICKUP)]
    [InlineData((int)RepairTicketItemStatus.COMPLETED)]
    [InlineData((int)RepairTicketItemStatus.CANCELLED)]
    public void Other_statuses_cannot_transition_to_in_progress(int statusValue)
    {
        Guid ticketId = Guid.NewGuid();
        Guid itemId = Guid.NewGuid();
        RepairTicketItemStatus status = (RepairTicketItemStatus)statusValue;
        RepairTicket ticket = CreateTicket(ticketId, itemId, status, RepairType.REPAIR,
            "Hỏng nguồn", "Thay nguồn", 10000, DateTimeOffset.UtcNow,
            Guid.NewGuid(), DateTimeOffset.UtcNow);

        DomainException exception = Assert.Throws<DomainException>(() =>
            ticket.StartRepairItem(itemId, DateTimeOffset.UtcNow.AddMinutes(1)));

        Assert.Equal(DomainExceptionCode.RepairStartConflict, exception.Code);
    }

    [Fact]
    public void Repeated_start_keeps_original_timestamps_and_does_not_replace_item()
    {
        Guid ticketId = Guid.NewGuid();
        Guid itemId = Guid.NewGuid();
        DateTimeOffset originalTime = new DateTimeOffset(2026, 1, 2, 3, 4, 0, TimeSpan.Zero);
        RepairTicket ticket = CreateTicket(ticketId, itemId, RepairTicketItemStatus.IN_PROGRESS,
            RepairType.REPAIR, "Hỏng nguồn", "Thay nguồn", 10000,
            originalTime.AddMinutes(-1), Guid.NewGuid(), originalTime);
        RepairTicketItem originalItem = ticket.Items.Single();

        RepairTicketItem result = ticket.StartRepairItem(itemId, originalTime.AddHours(1));

        Assert.Same(originalItem, result);
        Assert.Equal(originalTime, result.UpdatedAt);
        Assert.Equal(originalTime, ticket.UpdatedAt);
    }

    private static RepairTicket CreateTicket(Guid ticketId, Guid itemId, RepairTicketItemStatus status,
        RepairType? repairType, string? checkingResult, string? solutionDescription, long? totalAmount,
        DateTimeOffset? approvedAt, Guid? approvedBy, DateTimeOffset updatedAt)
    {
        RepairTicketItem item = RepairTicketItem.Restore(itemId, ticketId, Guid.NewGuid(), Guid.NewGuid(),
            "SERIAL-START", status, "Không lên nguồn", "Có xước nhẹ", repairType,
            checkingResult, solutionDescription, totalAmount, approvedAt, approvedBy, null, null, updatedAt);
        return RepairTicket.Restore(ticketId, Guid.NewGuid(), "Người mang máy", "0901234567",
            null, Guid.NewGuid(), null, updatedAt, updatedAt, null, new List<RepairTicketItem> { item });
    }
}
