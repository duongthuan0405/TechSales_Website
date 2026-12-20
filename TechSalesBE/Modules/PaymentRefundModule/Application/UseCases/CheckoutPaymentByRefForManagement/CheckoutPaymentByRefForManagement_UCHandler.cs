using CommonModule.BusinessExceptions;
using MediatR;
using PaymentRefundModule.Application.Exceptions;
using PaymentRefundModule.Application.Ports;
using PaymentRefundModule.Application.Repositories;
using PaymentRefundModule.Application.Services;
using PaymentRefundModule.Application.UseCases.CheckoutPaymentByRef;
using PaymentRefundModule.Domain.Entities;
using PaymentRefundModule.Domain.Enums;
using PaymentRefundModule.Domain.Rules;

namespace PaymentRefundModule.Application.UseCases.CheckoutPaymentByRefForManagement;

internal sealed class CheckoutPaymentByRefForManagement_UCHandler
    : IRequestHandler<CheckoutPaymentByRefForManagement_UCInput, CheckoutPaymentByRefForManagement_UCOutput>
{
    private readonly IManagedPaymentReferenceSource _orders;
    private readonly IPaymentRepository _payments;
    private readonly ITransactionMethodRepository _methods;
    private readonly PaymentCreationService _creation;
    private readonly ISender _sender;
    public CheckoutPaymentByRefForManagement_UCHandler(IManagedPaymentReferenceSource orders, IPaymentRepository payments,
        ITransactionMethodRepository methods, PaymentCreationService creation, ISender sender)
    {
        _orders = orders;
        _payments = payments;
        _methods = methods;
        _creation = creation;
        _sender = sender;
    }

    public async Task<CheckoutPaymentByRefForManagement_UCOutput> Handle(CheckoutPaymentByRefForManagement_UCInput request,
        CancellationToken cancellationToken)
    {
        PaymentType type = PaymentInputParser.RequiredType(request.Type);
        ManagedPaymentReferenceSource? reference = await _orders.GetAsync(type, request.RefId, cancellationToken);
        if (reference == null)
        {
            throw new BusinessException(BusinessExceptionCode.NOT_FOUND, BusinessExceptionMessage.PaymentReferenceNotFound);
        }
        if (!PaymentRules.CanCheckoutReference(reference.IsCancelled, reference.Amount))
        {
            throw new BusinessException(BusinessExceptionCode.CONFLICT, BusinessExceptionMessage.PaymentReferenceNotPayable);
        }
        List<Payment> history = await _payments.GetByRefIdAsync(reference.RefId, type, cancellationToken);
        if (history.Any(row => PaymentRules.IsPaid(row.Status)))
        {
            throw new BusinessException(BusinessExceptionCode.CONFLICT, BusinessExceptionMessage.PaymentAlreadyPaid);
        }
        List<Payment> pending = history.Where(row => PaymentRules.IsPending(row.Status)).ToList();
        if (pending.Count > 1)
        {
            throw new BusinessException(BusinessExceptionCode.CONFLICT, BusinessExceptionMessage.MultiplePendingPayments);
        }
        if (request.TransactionMethodId.HasValue)
        {
            TransactionMethod? method = await _methods.GetByIdAsync(request.TransactionMethodId.Value, cancellationToken);
            if (method == null)
            {
                throw new BusinessException(BusinessExceptionCode.NOT_FOUND, BusinessExceptionMessage.TransactionMethodNotFound);
            }
            if (!PaymentRules.CanOpenManagementCheckout(method))
            {
                throw new BusinessException(BusinessExceptionCode.CONFLICT, BusinessExceptionMessage.ManagementCheckoutOnlineRequired);
            }
            if (pending.Count == 0 || pending[0].TransactionMethodId != method.Id)
            {
                // Resolve the actual owner on the server. The client never supplies a CustomerId or amount.
                await _creation.ExecuteAsync(reference.CustomerId, type.ToString(), reference.RefId, method.Id,
                    replace: pending.Count == 1, cancellationToken);
            }
        }
        // Reuses reference/ownership/amount checks, gateway reconciliation and checkout concurrency locks.
        CheckoutPaymentByRef_UCOutput result = await _sender.Send(new CheckoutPaymentByRef_UCInput(reference.CustomerId,
            type.ToString(), reference.RefId, request.ClientIpAddress), cancellationToken);
        return new CheckoutPaymentByRefForManagement_UCOutput(result.PaymentId, result.PaymentUrl);
    }
}
