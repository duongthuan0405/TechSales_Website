using AfterSaleModule.Application.Repositories;
using AfterSaleModule.Application.Services;
using AfterSaleModule.Domain.Entities;
using AfterSaleModule.Domain.Rules;
using AfterSaleModule.Domain.ValueObjects;
using AfterSaleModule.Infrastructure.Persistence;
using AfterSaleModule.Infrastructure.Persistence.Models;
using Microsoft.EntityFrameworkCore;

namespace AfterSaleModule.Infrastructure.Repositories;

internal sealed class ReturnTicketRepository : IReturnTicketRepository
{
    private readonly AfterSaleDbContext _db;
    private readonly IAfterSaleTicketTransaction _transaction;

    public ReturnTicketRepository(AfterSaleDbContext db, IAfterSaleTicketTransaction transaction)
    {
        _db = db;
        _transaction = transaction;
    }

    public async Task SaveReviewAsync(ReturnTicket ticket, CancellationToken cancellationToken)
    {
        _transaction.EnsureLocked(ticket.Id);
        ReturnTicketDbModel row = await _db.ReturnTickets.Include(row => row.Items)
            .SingleAsync(row => row.Id == ticket.Id, cancellationToken);
        row.Status = ticket.Status;
        row.ReviewedBy = ticket.ReviewedBy;
        row.ReviewedAt = ticket.ReviewedAt;
        row.UpdatedAt = ticket.UpdatedAt;
        foreach (ReturnTicketItem item in ticket.Items)
        {
            ReturnTicketItemDbModel stored = row.Items.Single(stored => stored.Id == item.Id);
            stored.Decision = item.Decision;
            stored.CheckingDescription = item.CheckingDescription;
            stored.RefundAmount = item.RefundAmount;
            stored.StockDisposition = item.StockDisposition;
        }
    }

    public async Task SaveProgressAsync(ReturnTicket ticket, CancellationToken cancellationToken)
    {
        _transaction.EnsureLocked(ticket.Id);
        ReturnTicketDbModel row = await _db.ReturnTickets.Include(row => row.Items).SingleAsync(row => row.Id == ticket.Id, cancellationToken);
        row.UpdatedAt = ticket.UpdatedAt;
        foreach (ReturnTicketItem item in ticket.Items)
        {
            ReturnTicketItemDbModel stored = row.Items.Single(stored => stored.Id == item.Id);
            stored.InventoryProcessedAt = item.InventoryProcessedAt;
            stored.InventoryProcessedBy = item.InventoryProcessedBy;
            stored.ReturnedToCustomerAt = item.ReturnedToCustomerAt;
            stored.ReturnedToCustomerBy = item.ReturnedToCustomerBy;
        }
    }

    public async Task AddAsync(ReturnTicket ticket, CancellationToken cancellationToken)
    {
        ReturnTicketDbModel row = new ReturnTicketDbModel
        {
            Id = ticket.Id, OrderId = ticket.OrderId, CustomerId = ticket.CustomerId,
            ContactName = ticket.ContactName, ContactPhone = ticket.ContactPhone, ContactNote = ticket.ContactNote,
            CreatedBy = ticket.CreatedBy, ReasonDescription = ticket.ReasonDescription, Status = ticket.Status,
            CreatedAt = ticket.CreatedAt, UpdatedAt = ticket.UpdatedAt,
            Items = ticket.Items.Select(item => new ReturnTicketItemDbModel
            {
                Id = item.Id, ReturnTicketId = ticket.Id, ProductId = item.ProductId,
                SerialNumber = item.SerialNumber, Decision = item.Decision, CheckingDescription = item.CheckingDescription,
                RefundAmount = item.RefundAmount, StockDisposition = item.StockDisposition,
                InventoryProcessedAt = item.InventoryProcessedAt, ReturnedToCustomerAt = item.ReturnedToCustomerAt,
                InventoryProcessedBy = item.InventoryProcessedBy, ReturnedToCustomerBy = item.ReturnedToCustomerBy
            }).ToList()
        };
        await _db.ReturnTickets.AddAsync(row, cancellationToken);
    }

    public async Task SaveClosureAsync(ReturnTicket ticket, CancellationToken cancellationToken)
    {
        _transaction.EnsureLocked(ticket.Id);
        ReturnTicketDbModel row = await _db.ReturnTickets.Include(row => row.Items).SingleAsync(row => row.Id == ticket.Id, cancellationToken);
        row.Status = ticket.Status;
        row.UpdatedAt = ticket.UpdatedAt;
        row.CancellationReason = ticket.CancellationReason;
        row.CancelledBy = ticket.CancelledBy;
        row.CancelledAt = ticket.CancelledAt;
        row.CompletedAt = ticket.CompletedAt;
        row.CompletedBy = ticket.CompletedBy;
        foreach (ReturnTicketItem item in ticket.Items)
        {
            ReturnTicketItemDbModel stored = row.Items.Single(stored => stored.Id == item.Id);
            stored.ReturnedToCustomerAt = item.ReturnedToCustomerAt;
            stored.ReturnedToCustomerBy = item.ReturnedToCustomerBy;
        }
    }

    public async Task<ReturnTicket?> GetByIdAsync(Guid ticketId, Guid? customerId, CancellationToken cancellationToken)
    {
        IQueryable<ReturnTicketDbModel> query = _db.ReturnTickets.AsNoTracking().Where(ticket => ticket.Id == ticketId);
        if (customerId.HasValue)
        {
            query = query.Where(ticket => ticket.CustomerId == customerId.Value);
        }
        ReturnTicketDbModel? row = await query.Include(ticket => ticket.Items).SingleOrDefaultAsync(cancellationToken);
        if (row == null)
        {
            return null;
        }
        return Map(row);
    }

    public async Task<(List<ReturnTicket> Items, int TotalCount)> GetPageAsync(ReturnTicketFilter filter, CancellationToken cancellationToken)
    {
        if (!ReturnTicketReadRules.ValidPagination(filter.PageNumber, filter.PageSize))
        {
            throw new ArgumentOutOfRangeException(nameof(filter));
        }
        IQueryable<ReturnTicketDbModel> query = _db.ReturnTickets.AsNoTracking();
        if (filter.CustomerId.HasValue)
        {
            query = query.Where(ticket => ticket.CustomerId == filter.CustomerId.Value);
        }
        if (filter.Status.HasValue)
        {
            query = query.Where(ticket => ticket.Status == filter.Status.Value);
        }
        if (filter.OrderId.HasValue)
        {
            query = query.Where(ticket => ticket.OrderId == filter.OrderId.Value);
        }
        if (!string.IsNullOrEmpty(filter.ContactPhone))
        {
            query = query.Where(ticket => ticket.ContactPhone.Contains(filter.ContactPhone));
        }
        if (filter.From.HasValue)
        {
            query = query.Where(ticket => ticket.CreatedAt >= filter.From.Value);
        }
        if (filter.To.HasValue)
        {
            query = query.Where(ticket => ticket.CreatedAt <= filter.To.Value);
        }
        int totalCount = await query.CountAsync(cancellationToken);
        int offset = checked((filter.PageNumber - 1) * filter.PageSize);
        List<ReturnTicketDbModel> rows = await query.Include(ticket => ticket.Items)
            .OrderByDescending(ticket => ticket.CreatedAt).ThenByDescending(ticket => ticket.Id)
            .Skip(offset).Take(filter.PageSize).ToListAsync(cancellationToken);
        return (rows.Select(Map).ToList(), totalCount);
    }

    private static ReturnTicket Map(ReturnTicketDbModel row)
    {
        List<ReturnTicketItem> items = row.Items.OrderBy(item => item.ProductId)
            .ThenBy(item => item.SerialNumber, StringComparer.Ordinal)
            .Select(item => ReturnTicketItem.Restore(item.Id, row.Id, item.ProductId, item.SerialNumber,
                item.Decision, item.CheckingDescription, item.RefundAmount, item.StockDisposition,
                item.InventoryProcessedAt, item.ReturnedToCustomerAt, item.InventoryProcessedBy,
                item.ReturnedToCustomerBy)).ToList();
        return ReturnTicket.Restore(row.Id, row.OrderId, row.CustomerId, row.CreatedBy, row.ReasonDescription,
            row.ContactName, row.ContactPhone, row.ContactNote, row.CreatedAt, row.UpdatedAt, row.Status,
            row.ReviewedBy, row.ReviewedAt, row.CompletedAt, items, row.CancellationReason, row.CancelledBy,
            row.CancelledAt, row.CompletedBy);
    }
}
