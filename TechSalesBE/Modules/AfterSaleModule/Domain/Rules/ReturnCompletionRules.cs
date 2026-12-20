using AfterSaleModule.Domain.Entities;
using AfterSaleModule.Domain.Enums;
using AfterSaleModule.Domain.ValueObjects;
using AfterSaleModule.Domain.Constants;
namespace AfterSaleModule.Domain.Rules;
internal static class ReturnCompletionRules
{
    public static List<ReturnRemainingStep> RemainingSteps(ReturnTicket ticket, long successfulRefundAmount = 0)
    {
        List<ReturnRemainingStep> steps = new List<ReturnRemainingStep>();
        if (ticket.Status == ReturnTicketStatus.CANCELLED)
        {
            steps.Add(new ReturnRemainingStep(ReturnRemainingStepCode.Cancelled, null, Exceptions.DomainExceptionMessage.ReturnCancelled));
            return steps;
        }
        if (ticket.Status == ReturnTicketStatus.COMPLETED)
        {
            return steps;
        }
        if (!ticket.ApprovedRefundAmount.HasValue)
        {
            steps.Add(new ReturnRemainingStep(ReturnRemainingStepCode.ReviewRequired, null, Exceptions.DomainExceptionMessage.ReturnReviewRequired));
        }
        foreach (ReturnTicketItem item in ticket.Items)
        {
            if (item.Decision == ReturnItemDecision.ACCEPTED && !item.InventoryProcessedAt.HasValue)
            {
                steps.Add(new ReturnRemainingStep(ReturnRemainingStepCode.InventoryRequired, item.Id, Exceptions.DomainExceptionMessage.ReturnInventoryRequired));
            }
            if (item.Decision == ReturnItemDecision.REJECTED && !item.ReturnedToCustomerAt.HasValue)
            {
                steps.Add(new ReturnRemainingStep(ReturnRemainingStepCode.HandoverRequired, item.Id, Exceptions.DomainExceptionMessage.ReturnRejectedHandoverRequired));
            }
        }
        if (ticket.ApprovedRefundAmount.HasValue && ticket.ApprovedRefundAmount.Value > successfulRefundAmount)
        {
            steps.Add(new ReturnRemainingStep(ReturnRemainingStepCode.RefundIntegrationRequired, null, Exceptions.DomainExceptionMessage.ReturnRefundIntegrationRequired));
        }
        return steps;
    }
}
