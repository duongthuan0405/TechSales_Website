using FluentValidation;
using PaymentRefundModule.Application.Exceptions;
using PaymentRefundModule.Domain.Enums;
namespace PaymentRefundModule.Application.UseCases.GetRefundsForStaff;

internal sealed class GetRefundsForStaff_UCInput_Validator : AbstractValidator<GetRefundsForStaff_UCInput>
{
    public GetRefundsForStaff_UCInput_Validator()
    {
        RuleFor(input => input.PageNumber).InclusiveBetween(1, 1000000).WithMessage(BusinessExceptionMessage.RefundInputInvalid);
        RuleFor(input => input.PageSize).InclusiveBetween(1, 100).WithMessage(BusinessExceptionMessage.RefundInputInvalid);
        RuleFor(input => input.OrderId).Must(value => !value.HasValue || value.Value != Guid.Empty)
            .WithMessage(BusinessExceptionMessage.RefundInputInvalid);
        RuleFor(input => input.Status).Must(value => string.IsNullOrWhiteSpace(value)
            || Enum.GetNames<TransactionStatus>().Contains(value, StringComparer.OrdinalIgnoreCase))
            .WithMessage(BusinessExceptionMessage.RefundInputInvalid);
    }
}
