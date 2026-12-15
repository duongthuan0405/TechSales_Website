using AfterSaleModule.Application.Repositories;
using AfterSaleModule.Domain.Entities;
using AfterSaleModule.Infrastructure.Persistence;
using AfterSaleModule.Infrastructure.Persistence.Models;
using AfterSaleModule.Application.Services;
using Microsoft.EntityFrameworkCore;

namespace AfterSaleModule.Infrastructure.Repositories;

internal sealed class RepairTicketRepository : IRepairTicketRepository
{
    private readonly AfterSaleDbContext _db;
    private readonly IAfterSaleTicketTransaction _transaction;

    public RepairTicketRepository(AfterSaleDbContext db, IAfterSaleTicketTransaction transaction)
    {
        _db = db;
        _transaction = transaction;
    }

    public async Task AddAsync(RepairTicket ticket, CancellationToken cancellationToken)
    {
        RepairTicketDbModel row = new RepairTicketDbModel
        {
            Id = ticket.Id,
            CustomerId = ticket.CustomerId,
            ContactName = ticket.ContactName,
            ContactPhone = ticket.ContactPhone,
            ContactNote = ticket.ContactNote,
            CreatedBy = ticket.CreatedBy,
            Note = ticket.Note,
            CreatedAt = ticket.CreatedAt,
            UpdatedAt = ticket.UpdatedAt,
            Items = ticket.Items.Select(item => new RepairTicketItemDbModel
            {
                Id = item.Id,
                RepairTicketId = ticket.Id,
                OrderId = item.OrderId,
                ProductId = item.ProductId,
                SerialNumber = item.SerialNumber,
                Status = item.Status,
                ProblemDescription = item.ProblemDescription,
                ReceivedCondition = item.ReceivedCondition,
                RepairType = item.RepairType,
                CheckingResult = item.CheckingResult,
                SolutionDescription = item.SolutionDescription,
                TotalAmount = item.TotalAmount,
                CustomerApprovedAt = item.CustomerApprovedAt,
                CustomerApprovalRecordedBy = item.CustomerApprovalRecordedBy,
                RepairFinishedAt = item.RepairFinishedAt,
                DeliveredToCustomerAt = item.DeliveredToCustomerAt,
                CancellationReason = item.CancellationReason,
                CancelledBy = item.CancelledBy,
                CancelledAt = item.CancelledAt,
                UpdatedAt = item.UpdatedAt
            }).ToList()
        };
        await _db.RepairTickets.AddAsync(row, cancellationToken);
    }

    public async Task<RepairTicket?> GetByIdAsync(Guid ticketId, CancellationToken cancellationToken)
    {
        RepairTicketDbModel? row = await _db.RepairTickets.AsNoTracking()
            .Include(ticket => ticket.Items)
            .SingleOrDefaultAsync(ticket => ticket.Id == ticketId, cancellationToken);
        if (row == null)
        {
            return null;
        }

        List<RepairTicketItem> items = row.Items
            .OrderBy(item => item.ProductId)
            .ThenBy(item => item.SerialNumber, StringComparer.Ordinal)
            .Select(item => RepairTicketItem.Restore(item.Id, item.RepairTicketId, item.OrderId,
                item.ProductId, item.SerialNumber, item.Status, item.ProblemDescription,
                item.ReceivedCondition, item.RepairType, item.CheckingResult,
                item.SolutionDescription, item.TotalAmount, item.CustomerApprovedAt,
                item.CustomerApprovalRecordedBy, item.RepairFinishedAt,
                item.DeliveredToCustomerAt, item.UpdatedAt, item.CancellationReason,
                item.CancelledBy, item.CancelledAt))
            .ToList();
        return RepairTicket.Restore(row.Id, row.CustomerId, row.ContactName, row.ContactPhone,
            row.ContactNote, row.CreatedBy, row.Note, row.CreatedAt, row.UpdatedAt,
            row.CompletedAt, items);
    }

    public async Task SaveReviewAsync(RepairTicket ticket, Guid itemId, CancellationToken cancellationToken)
    {
        _transaction.EnsureRepairLocked(ticket.Id);
        RepairTicketDbModel row = await _db.RepairTickets.Include(stored => stored.Items)
            .SingleAsync(stored => stored.Id == ticket.Id, cancellationToken);
        RepairTicketItem item = ticket.Items.Single(stored => stored.Id == itemId);
        RepairTicketItemDbModel storedItem = row.Items.Single(stored => stored.Id == itemId);

        row.UpdatedAt = ticket.UpdatedAt;
        storedItem.RepairType = item.RepairType;
        storedItem.CheckingResult = item.CheckingResult;
        storedItem.SolutionDescription = item.SolutionDescription;
        storedItem.TotalAmount = item.TotalAmount;
        storedItem.UpdatedAt = item.UpdatedAt;
    }

    public async Task SaveApprovalAsync(RepairTicket ticket, Guid itemId, CancellationToken cancellationToken)
    {
        _transaction.EnsureRepairLocked(ticket.Id);
        RepairTicketDbModel row = await _db.RepairTickets.Include(stored => stored.Items)
            .SingleAsync(stored => stored.Id == ticket.Id, cancellationToken);
        RepairTicketItem item = ticket.Items.Single(stored => stored.Id == itemId);
        RepairTicketItemDbModel storedItem = row.Items.Single(stored => stored.Id == itemId);

        row.UpdatedAt = ticket.UpdatedAt;
        storedItem.CustomerApprovedAt = item.CustomerApprovedAt;
        storedItem.CustomerApprovalRecordedBy = item.CustomerApprovalRecordedBy;
        storedItem.UpdatedAt = item.UpdatedAt;
    }

    public async Task SaveItemProgressAsync(RepairTicket ticket, Guid itemId, CancellationToken cancellationToken)
    {
        _transaction.EnsureRepairLocked(ticket.Id);
        RepairTicketDbModel row = await _db.RepairTickets.Include(stored => stored.Items)
            .SingleAsync(stored => stored.Id == ticket.Id, cancellationToken);
        RepairTicketItem item = ticket.Items.Single(stored => stored.Id == itemId);
        RepairTicketItemDbModel storedItem = row.Items.Single(stored => stored.Id == itemId);

        row.UpdatedAt = ticket.UpdatedAt;
        storedItem.Status = item.Status;
        storedItem.UpdatedAt = item.UpdatedAt;
    }

    public async Task SaveFinishAsync(RepairTicket ticket, Guid itemId, CancellationToken cancellationToken)
    {
        _transaction.EnsureRepairLocked(ticket.Id);
        RepairTicketDbModel row = await _db.RepairTickets.Include(stored => stored.Items)
            .SingleAsync(stored => stored.Id == ticket.Id, cancellationToken);
        RepairTicketItem item = ticket.Items.Single(stored => stored.Id == itemId);
        RepairTicketItemDbModel storedItem = row.Items.Single(stored => stored.Id == itemId);

        row.UpdatedAt = ticket.UpdatedAt;
        storedItem.Status = item.Status;
        storedItem.SolutionDescription = item.SolutionDescription;
        storedItem.RepairFinishedAt = item.RepairFinishedAt;
        storedItem.UpdatedAt = item.UpdatedAt;
    }

    public async Task SaveDeliveryAsync(RepairTicket ticket, List<Guid> itemIds,
        CancellationToken cancellationToken)
    {
        _transaction.EnsureRepairLocked(ticket.Id);
        RepairTicketDbModel row = await _db.RepairTickets.Include(stored => stored.Items)
            .SingleAsync(stored => stored.Id == ticket.Id, cancellationToken);

        row.UpdatedAt = ticket.UpdatedAt;
        row.CompletedAt = ticket.CompletedAt;
        foreach (Guid itemId in itemIds)
        {
            RepairTicketItem item = ticket.Items.Single(stored => stored.Id == itemId);
            RepairTicketItemDbModel storedItem = row.Items.Single(stored => stored.Id == itemId);
            storedItem.Status = item.Status;
            storedItem.DeliveredToCustomerAt = item.DeliveredToCustomerAt;
            storedItem.UpdatedAt = item.UpdatedAt;
        }
    }

    public async Task SaveCancellationAsync(RepairTicket ticket, Guid itemId,
        CancellationToken cancellationToken)
    {
        _transaction.EnsureRepairLocked(ticket.Id);
        RepairTicketDbModel row = await _db.RepairTickets.Include(stored => stored.Items)
            .SingleAsync(stored => stored.Id == ticket.Id, cancellationToken);
        RepairTicketItem item = ticket.Items.Single(stored => stored.Id == itemId);
        RepairTicketItemDbModel storedItem = row.Items.Single(stored => stored.Id == itemId);

        row.UpdatedAt = ticket.UpdatedAt;
        row.CompletedAt = ticket.CompletedAt;
        storedItem.Status = item.Status;
        storedItem.TotalAmount = item.TotalAmount;
        storedItem.CancellationReason = item.CancellationReason;
        storedItem.CancelledBy = item.CancelledBy;
        storedItem.CancelledAt = item.CancelledAt;
        storedItem.DeliveredToCustomerAt = item.DeliveredToCustomerAt;
        storedItem.UpdatedAt = item.UpdatedAt;
    }

    public async Task SaveCancelledDeliveryAsync(RepairTicket ticket, List<Guid> itemIds,
        CancellationToken cancellationToken)
    {
        _transaction.EnsureRepairLocked(ticket.Id);
        RepairTicketDbModel row = await _db.RepairTickets.Include(stored => stored.Items)
            .SingleAsync(stored => stored.Id == ticket.Id, cancellationToken);

        row.UpdatedAt = ticket.UpdatedAt;
        row.CompletedAt = ticket.CompletedAt;
        foreach (Guid itemId in itemIds)
        {
            RepairTicketItem item = ticket.Items.Single(stored => stored.Id == itemId);
            RepairTicketItemDbModel storedItem = row.Items.Single(stored => stored.Id == itemId);
            storedItem.DeliveredToCustomerAt = item.DeliveredToCustomerAt;
            storedItem.UpdatedAt = item.UpdatedAt;
        }
    }
}
