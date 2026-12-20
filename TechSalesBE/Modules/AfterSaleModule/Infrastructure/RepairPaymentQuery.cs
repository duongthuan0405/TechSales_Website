using AfterSaleModule.Contracts;
using AfterSaleModule.Domain.Rules;
using AfterSaleModule.Domain.ValueObjects;
using AfterSaleModule.Infrastructure.Persistence;
using AfterSaleModule.Infrastructure.Persistence.Models;
using Microsoft.EntityFrameworkCore;

namespace AfterSaleModule.Infrastructure;

internal sealed class RepairPaymentQuery : IRepairPaymentQuery
{
    private readonly AfterSaleDbContext _db;

    public RepairPaymentQuery(AfterSaleDbContext db)
    {
        _db = db;
    }

    public async Task<RepairPaymentSnapshot?> GetAsync(Guid repairId, CancellationToken cancellationToken = default)
    {
        RepairTicketDbModel? ticket = await _db.RepairTickets.AsNoTracking().Include(row => row.Items)
            .SingleOrDefaultAsync(row => row.Id == repairId, cancellationToken);
        if (ticket == null)
        {
            return null;
        }

        List<RepairBillingItem> billingItems = ticket.Items.Select(item => new RepairBillingItem(
            item.Status,
            item.RepairType,
            item.CheckingResult,
            item.SolutionDescription,
            item.TotalAmount,
            item.CustomerApprovedAt,
            item.CustomerApprovalRecordedBy,
            item.RepairFinishedAt,
            item.Id)).ToList();
        RepairBillingAssessment assessment = RepairTicketBillingRules.Assess(billingItems);
        return new RepairPaymentSnapshot(ticket.CustomerId, assessment.AmountPayable);
    }
}
