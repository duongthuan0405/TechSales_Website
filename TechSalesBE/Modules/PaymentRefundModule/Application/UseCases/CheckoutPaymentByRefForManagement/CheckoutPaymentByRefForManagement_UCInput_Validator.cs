using PaymentRefundModule.Domain.Rules;
using FluentValidation;
using PaymentRefundModule.Application.Exceptions;

namespace PaymentRefundModule.Application.UseCases.CheckoutPaymentByRefForManagement;

internal sealed class CheckoutPaymentByRefForManagement_UCInput_Validator : AbstractValidator<CheckoutPaymentByRefForManagement_UCInput>
{
    public CheckoutPaymentByRefForManagement_UCInput_Validator()
    {
        RuleFor(input => input.Type).Must(PaymentRules.ValidType).WithMessage(BusinessExceptionMessage.PaymentTypeInvalid);
        RuleFor(input => input.RefId).NotEmpty().WithMessage(BusinessExceptionMessage.PaymentReferenceInvalid);
        RuleFor(input => input.TransactionMethodId).Must(id => !id.HasValue || id.Value != Guid.Empty)
            .WithMessage(BusinessExceptionMessage.TransactionMethodNotFound);
    }
}
