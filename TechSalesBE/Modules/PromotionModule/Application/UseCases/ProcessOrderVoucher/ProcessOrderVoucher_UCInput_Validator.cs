using FluentValidation;
using PromotionModule.Application.Exceptions;

namespace PromotionModule.Application.UseCases.ProcessOrderVoucher;

internal sealed class ProcessOrderVoucher_UCInput_Validator : AbstractValidator<ProcessOrderVoucher_UCInput>
{
    public ProcessOrderVoucher_UCInput_Validator()
    {
        RuleFor(input => input.OrderId).NotEmpty().WithMessage(VoucherUsageMessage.Invalid);
        When(input => !input.Restore, () =>
        {
            RuleFor(input => input.VoucherId).NotEmpty().WithMessage(VoucherUsageMessage.Invalid);
            RuleFor(input => input.CustomerId).NotEmpty().WithMessage(VoucherUsageMessage.Invalid);
            RuleFor(input => input.ProductAmount).GreaterThanOrEqualTo(0).WithMessage(VoucherUsageMessage.Invalid);
            RuleFor(input => input.DiscountAmount).GreaterThanOrEqualTo(0).WithMessage(VoucherUsageMessage.Invalid);
        });
    }
}
