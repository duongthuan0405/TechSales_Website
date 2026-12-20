using PaymentRefundModule.Domain.Rules;
using FluentValidation;
using PaymentRefundModule.Application.Exceptions;

namespace PaymentRefundModule.Application.UseCases.ReplacePaymentForManagement;

internal sealed class ReplacePaymentForManagement_UCInput_Validator : AbstractValidator<ReplacePaymentForManagement_UCInput>
{
    public ReplacePaymentForManagement_UCInput_Validator()
    {
        RuleFor(input => input.Type).Must(PaymentRules.ValidType).WithMessage(BusinessExceptionMessage.PaymentTypeInvalid);
        RuleFor(input => input.RefId).NotEmpty().WithMessage(BusinessExceptionMessage.PaymentReferenceInvalid);
        RuleFor(input => input.TransactionMethodId).NotEmpty().WithMessage(BusinessExceptionMessage.TransactionMethodNotFound);
    }
}
