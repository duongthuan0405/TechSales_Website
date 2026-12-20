using FluentValidation;
using InventoryModule.Domain.Rules;
namespace InventoryModule.Application.UseCases.ReceiveReturnStock;
internal sealed class ReceiveReturnStock_UCInput_Validator : AbstractValidator<ReceiveReturnStock_UCInput>
{
    public ReceiveReturnStock_UCInput_Validator()
    {
        RuleFor(input => input).Must(input => ReturnStockRules.Valid(input.OperationId, input.ProductId, input.SerialNumber, input.TargetStatus)).WithMessage(ReturnStockRules.InvalidMessage);
    }
}
