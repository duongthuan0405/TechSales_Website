using AfterSaleModule.Domain.ValueObjects;
namespace AfterSaleModule.Application.UseCases.CompleteReturnTicket;
public sealed record CompleteReturnTicket_UCOutput(Guid Id, string Status, DateTimeOffset? CompletedAt,
    long? ApprovedRefundAmount, List<ReturnRemainingStep> RemainingSteps);
