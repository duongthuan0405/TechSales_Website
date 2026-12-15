using AfterSaleModule.Application.Repositories;
using AfterSaleModule.Domain.Entities;
using AfterSaleModule.Infrastructure.Persistence;
using AfterSaleModule.Infrastructure.Persistence.Models;

namespace AfterSaleModule.Infrastructure.Repositories;

internal sealed class RepairTicketRepository : IRepairTicketRepository
{
    private readonly AfterSaleDbContext _db;

    public RepairTicketRepository(AfterSaleDbContext db)
    {
        _db = db;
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
                UpdatedAt = item.UpdatedAt
            }).ToList()
        };
        await _db.RepairTickets.AddAsync(row, cancellationToken);
    }
}
