using FluentValidation;
using OrderingModule.Application.Exceptions;
using OrderingModule.Domain.Rules;

namespace OrderingModule.Application.UseCases.Orders.GetSerialSales;

internal sealed class GetSerialSales_UCInput_Validator : AbstractValidator<GetSerialSales_UCInput>
{
    public GetSerialSales_UCInput_Validator()
    {
        RuleFor(input => input.SerialNumber).Must(OrderSerialQueryRules.ValidSerial)
            .WithMessage(BusinessExceptionMessage.InvalidSerialNumber);
        RuleFor(input => input.ProductId).Must(OrderSerialQueryRules.ValidProductFilter)
            .WithMessage(BusinessExceptionMessage.InvalidProductId);
    }
}
