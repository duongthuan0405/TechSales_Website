using AfterSaleModule.Application.Exceptions;
using AfterSaleModule.Application.Messages;
using AfterSaleModule.Application.Repositories;
using AfterSaleModule.Domain.Entities;
using AfterSaleModule.Domain.Rules;
using AfterSaleModule.Domain.ValueObjects;
using CommonModule.BusinessExceptions;
using MediatR;

namespace AfterSaleModule.Application.UseCases.GetRepairBilling;

internal sealed class GetRepairBilling_UCHandler
    : IRequestHandler<GetRepairBilling_UCInput, GetRepairBilling_UCOutput>
{
    private readonly IRepairTicketRepository _tickets;

    public GetRepairBilling_UCHandler(IRepairTicketRepository tickets)
    {
        _tickets = tickets;
    }

    public async Task<GetRepairBilling_UCOutput> Handle(GetRepairBilling_UCInput input,
        CancellationToken cancellationToken)
    {
        RepairTicket? ticket = await _tickets.GetByIdAsync(input.RepairTicketId, cancellationToken);
        if (ticket == null)
        {
            throw new BusinessException(BusinessExceptionCode.NOT_FOUND,
                BusinessExceptionMessage.RepairTicketNotFound);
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

        List<GetRepairBillingItemOutput> itemOutputs = assessment.Items.Select(item =>
            new GetRepairBillingItemOutput(item.ItemId, item.Status.ToString(), item.Amount,
                item.IsValid, MapReasons(item.Reasons))).ToList();
        List<GetRepairBillingReasonOutput> reasons = MapReasons(assessment.Reasons);

        return new GetRepairBilling_UCOutput(ticket.Id, ticket.CustomerId,
            assessment.AmountPayable, assessment.ReadyToPay, itemOutputs, reasons);
    }

    private static List<GetRepairBillingReasonOutput> MapReasons(List<RepairBillingReasonCode> reasonCodes)
    {
        return reasonCodes.Select(reasonCode => new GetRepairBillingReasonOutput(
            reasonCode.ToString(), RepairBillingReasonMessage.GetMessage(reasonCode))).ToList();
    }
}
