using CommonModule.BusinessExceptions;
using MediatR;
using PaymentRefundModule.Application.Exceptions;
using PaymentRefundModule.Application.Ports;
using PaymentRefundModule.Application.Repositories;
using PaymentRefundModule.Application.Services;
using PaymentRefundModule.Application.Services.Payments;
using PaymentRefundModule.Domain.Entities;
using PaymentRefundModule.Domain.Enums;
using PaymentRefundModule.Domain.Rules;

namespace PaymentRefundModule.Application.UseCases.CheckoutPaymentByRef;

internal sealed class CheckoutPaymentByRef_UCHandler : IRequestHandler<CheckoutPaymentByRef_UCInput, CheckoutPaymentByRef_UCOutput>
{
    private readonly IPaymentReferenceQuery _references;
    private readonly IPaymentRepository _payments;
    private readonly IExecuteAtomically _transaction;
    private readonly IPaymentLockService _paymentLock;
    private readonly PaymentCheckoutService _checkout;

    public CheckoutPaymentByRef_UCHandler(IPaymentReferenceQuery references, IPaymentRepository payments,
        IExecuteAtomically transaction, IPaymentLockService paymentLock, PaymentCheckoutService checkout)
    {
        _references = references;
        _payments = payments;
        _transaction = transaction;
        _paymentLock = paymentLock;
        _checkout = checkout;
    }

    public async Task<CheckoutPaymentByRef_UCOutput> Handle(CheckoutPaymentByRef_UCInput request, CancellationToken cancellationToken)
    {
        PaymentType type = PaymentInputParser.RequiredType(request.Type);
        Guid paymentId = await _transaction.ExecuteAtomicallyAsync(async () =>
        {
            if (!await _paymentLock.TryLockReferenceAsync(type, request.RefId, cancellationToken))
            {
                throw new BusinessException(BusinessExceptionCode.CONFLICT, BusinessExceptionMessage.CheckoutInProgress);
            }
            PaymentReferenceSnapshot? reference = await _references.GetAsync(type, request.RefId,
                request.CustomerId, cancellationToken);
            if (reference == null)
            {
                throw new BusinessException(BusinessExceptionCode.NOT_FOUND, BusinessExceptionMessage.PaymentReferenceNotFound);
            }
            if (!reference.IsOwned)
            {
                throw new BusinessException(BusinessExceptionCode.FORBIDDEN, BusinessExceptionMessage.PaymentNotOwned);
            }
            if (!PaymentRules.CanCheckoutReference(reference.IsCancelled, reference.Amount))
            {
                throw new BusinessException(BusinessExceptionCode.CONFLICT, BusinessExceptionMessage.PaymentReferenceNotPayable);
            }

            List<Payment> history = await _payments.GetByRefIdAsync(request.RefId, type, cancellationToken);
            if (history.Any(payment => PaymentRules.IsPaid(payment.Status)))
            {
                throw new BusinessException(BusinessExceptionCode.CONFLICT, BusinessExceptionMessage.PaymentAlreadyPaid);
            }
            List<Payment> pending = history.Where(payment => PaymentRules.IsPending(payment.Status)).ToList();
            if (pending.Count > 1)
            {
                throw new BusinessException(BusinessExceptionCode.CONFLICT, BusinessExceptionMessage.MultiplePendingPayments);
            }
            if (pending.Count == 0)
            {
                throw new BusinessException(BusinessExceptionCode.CONFLICT, BusinessExceptionMessage.PendingPaymentRequired);
            }
            Payment selected = pending[0];
            if (!PaymentRules.MatchesReferenceAmount(selected.Amount, reference.Amount))
            {
                throw new BusinessException(BusinessExceptionCode.CONFLICT, BusinessExceptionMessage.PaymentReferenceAmountChanged);
            }
            return selected.Id;
        }, cancellationToken);

        PaymentCheckoutSession result = await _checkout.CheckoutAsync(request.CustomerId,
            paymentId, request.ClientIpAddress, cancellationToken);
        return new CheckoutPaymentByRef_UCOutput(result.PaymentId, result.PaymentUrl);
    }
}
