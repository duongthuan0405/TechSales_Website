using FluentValidation;
using InventoryModule.Domain.Rules;

namespace InventoryModule.Application.UseCases.ProcessOrderInventory;

internal sealed class ProcessOrderInventory_UCInput_Validator : AbstractValidator<ProcessOrderInventory_UCInput>
{
    public ProcessOrderInventory_UCInput_Validator()
    {
        RuleFor(input => input.OrderId).NotEmpty().WithMessage(ReservationRules.InvalidMessage);
        RuleFor(input => input.Operation).IsInEnum().WithMessage(ReservationRules.InvalidMessage);
        RuleFor(input => input.Items).NotNull().WithMessage(ReservationRules.InvalidMessage);
        RuleFor(input => input.Units).NotNull().WithMessage(ReservationRules.InvalidMessage);
        RuleFor(input => input.Units).NotEmpty()
            .When(input => input.Operation == InventoryOperation.Allocate || input.Operation == InventoryOperation.Sell)
            .WithMessage(ReservationRules.InvalidMessage);
        RuleFor(input => input.Items).NotEmpty().When(input => input.Operation == InventoryOperation.Reserve).WithMessage(ReservationRules.InvalidMessage);
        RuleForEach(input => input.Items).Must(item => item != null && item.ProductId != Guid.Empty && item.Quantity > 0).WithMessage(ReservationRules.InvalidMessage);
        RuleForEach(input => input.Units).Must(unit => unit != null && unit.ProductId != Guid.Empty && ProductUnitRules.IsValidSerialNumber(unit.SerialNumber)).WithMessage(ReservationRules.InvalidMessage);
    }
}
