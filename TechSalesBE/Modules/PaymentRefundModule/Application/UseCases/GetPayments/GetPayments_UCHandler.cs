using CommonModule.BusinessExceptions;
using MediatR;
using PaymentRefundModule.Application.Exceptions;
using PaymentRefundModule.Application.Repositories;
using PaymentRefundModule.Application.Services;
using PaymentRefundModule.Domain.Entities;
using PaymentRefundModule.Domain.Enums;
using PaymentRefundModule.Domain.Rules;

namespace PaymentRefundModule.Application.UseCases.GetPayments;

internal sealed class GetPayments_UCHandler : IRequestHandler<GetPayments_UCInput, GetPayments_UCOutput>
{
    private readonly IPaymentRepository _payments;
    private readonly PaymentOwnershipService _ownership;

    public GetPayments_UCHandler(IPaymentRepository payments, PaymentOwnershipService ownership)
    {
        _payments = payments;
        _ownership = ownership;
    }

    public async Task<GetPayments_UCOutput> Handle(GetPayments_UCInput request, CancellationToken cancellationToken)
    {
        PaymentType? type = PaymentInputParser.OptionalType(request.Type);
        TransactionStatus? status = PaymentInputParser.OptionalStatus(request.Status);

        List<Payment> payments = type.HasValue && request.RefId.HasValue
            ? await _payments.GetByRefIdAsync(request.RefId.Value, type.Value, cancellationToken)
            : await _payments.GetAllAsync(cancellationToken);
        List<Payment> ownedPayments = new List<Payment>();
        List<GetPayments_UCOutput.PaymentInfo> items = new List<GetPayments_UCOutput.PaymentInfo>();
        foreach (Payment payment in payments)
        {
            if (type.HasValue && payment.Type != type.Value)
            {
                continue;
            }
            Guid? refId = payment.OrderId;
            if (payment.Type == PaymentType.REPAIR)
            {
                refId = payment.RepairRequestId;
            }
            if (request.RefId.HasValue && refId != request.RefId.Value)
            {
                continue;
            }
            if (!await _ownership.IsOwnedAsync(payment, request.CustomerId, cancellationToken))
            {
                continue;
            }
            ownedPayments.Add(payment);
            if (status.HasValue && payment.Status != status.Value)
            {
                continue;
            }
            items.Add(new GetPayments_UCOutput.PaymentInfo(payment.Id, payment.Type.ToString(), payment.OrderId, payment.RepairRequestId, payment.TransactionMethodId, payment.Status.ToString(), payment.Amount, payment.TransactionRef, payment.FailureReason, payment.CompletedAt, payment.CreatedAt, payment.UpdatedAt));
        }

        int totalCount = items.Count;
        List<GetPayments_UCOutput.PaymentInfo> page = items.OrderByDescending(item => item.CreatedAt)
            .ThenBy(item => item.Id).Skip((request.PageNumber - 1) * request.PageSize).Take(request.PageSize).ToList();
        string? overallStatus = type.HasValue && request.RefId.HasValue
            ? PaymentSummaryRules.GetOverallStatus(ownedPayments) : null;
        return new GetPayments_UCOutput(page, totalCount, request.PageNumber, request.PageSize, overallStatus);
    }
}
