using PaymentRefundModule.Domain.Enums;
using CommonModule.BusinessExceptions;
using MediatR;
using PaymentRefundModule.Application.Exceptions;
using PaymentRefundModule.Application.Ports;
using PaymentRefundModule.Application.Services;
using PaymentRefundModule.Domain.Rules;

namespace PaymentRefundModule.Application.UseCases.CreatePaymentForManagement;

internal sealed class CreatePaymentForManagement_UCHandler
    : IRequestHandler<CreatePaymentForManagement_UCInput, CreatePaymentForManagement_UCOutput>
{
    private readonly IManagedPaymentReferenceSource _orders;
    private readonly PaymentCreationService _creation;
    public CreatePaymentForManagement_UCHandler(IManagedPaymentReferenceSource orders, PaymentCreationService creation)
    {
        _orders = orders;
        _creation = creation;
    }

    public async Task<CreatePaymentForManagement_UCOutput> Handle(CreatePaymentForManagement_UCInput request,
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
        (Guid paymentId, Guid? replacedId) = await _creation.ExecuteAsync(reference.CustomerId, type.ToString(), reference.RefId,
            request.TransactionMethodId, replace: false, cancellationToken);
        return new CreatePaymentForManagement_UCOutput(paymentId);
    }
}
