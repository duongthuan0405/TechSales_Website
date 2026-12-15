using FluentValidation;
using InventoryModule.Application.Exceptions;
using InventoryModule.Domain.Rules;

namespace InventoryModule.Application.UseCases.GetSerialUnits;

internal sealed class GetSerialUnits_UCInput_Validator : AbstractValidator<GetSerialUnits_UCInput>
{
    public GetSerialUnits_UCInput_Validator()
    {
        RuleFor(input => input.SerialNumber).Must(SerialUnitQueryRules.ValidSerial).WithMessage(BusinessExceptionMessage.InvalidSerialNumber);
        RuleFor(input => input.ProductId).Must(SerialUnitQueryRules.ValidProductFilter).WithMessage(BusinessExceptionMessage.InvalidProductId);
    }
}
