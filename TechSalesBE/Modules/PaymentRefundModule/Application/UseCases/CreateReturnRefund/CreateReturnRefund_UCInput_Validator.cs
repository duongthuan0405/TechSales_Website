using FluentValidation;
using PaymentRefundModule.Application.Exceptions;

namespace PaymentRefundModule.Application.UseCases.CreateReturnRefund;

internal sealed class CreateReturnRefund_UCInput_Validator : AbstractValidator<CreateReturnRefund_UCInput>
{
    public CreateReturnRefund_UCInput_Validator()
    {
        RuleFor(input => input.ReturnTicketId).NotEmpty().WithMessage(BusinessExceptionMessage.RefundInputInvalid);
    }
}
