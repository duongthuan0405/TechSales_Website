using FluentValidation;
using PaymentRefundModule.Application.Exceptions;
using PaymentRefundModule.Domain.Enums;
namespace PaymentRefundModule.Application.UseCases.ConfirmManualRefund;

internal sealed class ConfirmManualRefund_UCInput_Validator : AbstractValidator<ConfirmManualRefund_UCInput>
{
    public ConfirmManualRefund_UCInput_Validator()
    {
        RuleFor(input => input.Id).NotEmpty().WithMessage(BusinessExceptionMessage.RefundInputInvalid);
        RuleFor(input => input.ActorId).NotEmpty().WithMessage(BusinessExceptionMessage.RefundInputInvalid);
        RuleFor(input => input.Reference).NotEmpty().WithMessage(BusinessExceptionMessage.RefundInputInvalid)
            .MaximumLength(255).WithMessage(BusinessExceptionMessage.RefundInputInvalid);
    }
}
