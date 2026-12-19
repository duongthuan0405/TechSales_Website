using MediatR;
using PaymentRefundModule.Application.Repositories;
using PaymentRefundModule.Application.Services;
using PaymentRefundModule.Domain.Enums;
using PaymentRefundModule.Domain.Rules;

namespace PaymentRefundModule.Application.UseCases.GetPaymentsForStaff;

internal sealed class GetPaymentsForStaff_UCHandler : IRequestHandler<GetPaymentsForStaff_UCInput, GetPaymentsForStaff_UCOutput>
{
    private readonly IPaymentRepository _payments;

    public GetPaymentsForStaff_UCHandler(IPaymentRepository payments)
    {
        _payments = payments;
    }

    public async Task<GetPaymentsForStaff_UCOutput> Handle(GetPaymentsForStaff_UCInput request, CancellationToken cancellationToken)
    {
        PaymentType? type = PaymentInputParser.OptionalType(request.Type);
        string? overallStatus = type.HasValue && request.RefId.HasValue
            ? PaymentSummaryRules.GetOverallStatus(await _payments.GetByRefIdAsync(request.RefId.Value, type.Value, cancellationToken))
            : null;
        var page = await _payments.GetPageAsync(request.PageNumber, request.PageSize,
            type, PaymentInputParser.OptionalStatus(request.Status), request.RefId, cancellationToken);
        List<GetPaymentsForStaff_UCOutput.PaymentInfo> items = page.Items.Select(payment =>
            new GetPaymentsForStaff_UCOutput.PaymentInfo(payment.Id, payment.Type.ToString(), payment.OrderId,
                payment.RepairRequestId, payment.TransactionMethodId, payment.Status.ToString(), payment.Amount,
                payment.TransactionRef, payment.FailureReason, payment.CompletedAt, payment.CreatedAt, payment.UpdatedAt)).ToList();
        return new GetPaymentsForStaff_UCOutput(items, page.TotalCount, request.PageNumber, request.PageSize, overallStatus);
    }
}
