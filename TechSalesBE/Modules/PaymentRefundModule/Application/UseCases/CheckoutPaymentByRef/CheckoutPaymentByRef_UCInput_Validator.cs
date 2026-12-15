using FluentValidation;
using PaymentRefundModule.Application.Exceptions;
using PaymentRefundModule.Domain.Rules;

namespace PaymentRefundModule.Application.UseCases.CheckoutPaymentByRef;

internal sealed class CheckoutPaymentByRef_UCInput_Validator : AbstractValidator<CheckoutPaymentByRef_UCInput>
{
    public CheckoutPaymentByRef_UCInput_Validator()
    {
        RuleFor(input => input.CustomerId).NotEmpty().WithMessage(BusinessExceptionMessage.CustomerIdInvalid);
        RuleFor(input => input.Type).Must(PaymentRules.ValidType).WithMessage(BusinessExceptionMessage.PaymentTypeInvalid);
        RuleFor(input => input.RefId).NotEmpty().WithMessage(BusinessExceptionMessage.PaymentReferenceInvalid);
    }
}
