using AfterSaleModule.Domain.Enums;
using AfterSaleModule.Infrastructure.Persistence.Models;

namespace AfterSaleModule.Infrastructure.Queries;

internal static class RepairTicketStatusQuery
{
    internal static IQueryable<RepairTicketDbModel> Apply(
        IQueryable<RepairTicketDbModel> query, RepairTicketStatus status)
    {
        if (status == RepairTicketStatus.CANCELLED)
        {
            return query.Where(ticket => ticket.Items.Any()
                && !ticket.Items.Any(item => item.Status != RepairTicketItemStatus.CANCELLED
                    || item.DeliveredToCustomerAt == null));
        }
        if (status == RepairTicketStatus.COMPLETED)
        {
            return query.Where(ticket => ticket.Items.Any()
                && !ticket.Items.Any(item => item.DeliveredToCustomerAt == null
                    || (item.Status != RepairTicketItemStatus.COMPLETED
                        && item.Status != RepairTicketItemStatus.CANCELLED))
                && ticket.Items.Any(item => item.Status == RepairTicketItemStatus.COMPLETED));
        }
        if (status == RepairTicketStatus.READY_FOR_PICKUP)
        {
            return query.Where(ticket => ticket.Items.Any()
                && !ticket.Items.Any(item => !(item.DeliveredToCustomerAt != null
                    && (item.Status == RepairTicketItemStatus.COMPLETED
                        || item.Status == RepairTicketItemStatus.CANCELLED))
                    && item.Status != RepairTicketItemStatus.READY_FOR_PICKUP
                    && item.Status != RepairTicketItemStatus.CANCELLED)
                && !ticket.Items.All(item => item.Status == RepairTicketItemStatus.CANCELLED
                    && item.DeliveredToCustomerAt != null)
                && !(!ticket.Items.Any(item => item.DeliveredToCustomerAt == null
                    || (item.Status != RepairTicketItemStatus.COMPLETED
                        && item.Status != RepairTicketItemStatus.CANCELLED))));
        }
        if (status == RepairTicketStatus.CHECKING)
        {
            return query.Where(ticket => !ticket.Items.Any(item => item.Status != RepairTicketItemStatus.CHECKING));
        }

        return query.Where(ticket => ticket.Items.Any()
            && !ticket.Items.All(item => item.Status == RepairTicketItemStatus.CANCELLED
                && item.DeliveredToCustomerAt != null)
            && !(!ticket.Items.Any(item => item.DeliveredToCustomerAt == null
                || (item.Status != RepairTicketItemStatus.COMPLETED
                    && item.Status != RepairTicketItemStatus.CANCELLED))
                && ticket.Items.Any(item => item.Status == RepairTicketItemStatus.COMPLETED))
            && !(!ticket.Items.Any(item => !(item.DeliveredToCustomerAt != null
                && (item.Status == RepairTicketItemStatus.COMPLETED
                    || item.Status == RepairTicketItemStatus.CANCELLED))
                && item.Status != RepairTicketItemStatus.READY_FOR_PICKUP
                && item.Status != RepairTicketItemStatus.CANCELLED))
            && !ticket.Items.All(item => item.Status == RepairTicketItemStatus.CHECKING));
    }

}
