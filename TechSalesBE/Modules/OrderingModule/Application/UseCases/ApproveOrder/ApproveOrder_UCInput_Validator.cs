using FluentValidation;
using OrderingModule.Application.Exceptions;
using OrderingModule.Domain.Exceptions;
using OrderingModule.Domain.Rules;

namespace OrderingModule.Application.UseCases.ApproveOrder;

internal sealed class ApproveOrder_UCInput_Validator : AbstractValidator<ApproveOrder_UCInput>
{
    public ApproveOrder_UCInput_Validator()
    {
        RuleFor(input => input.OrderId).NotEmpty().WithMessage(BusinessExceptionMessage.InvalidOrderId);
        RuleFor(input => input.Units).NotEmpty().WithMessage(DomainExceptionMessage.InvalidOrderItemUnit);
        RuleForEach(input => input.Units)
            .Must(unit => unit != null && unit.ProductId != Guid.Empty && OrderItemUnitRules.IsValidSerialNumber(unit.SerialNumber))
            .WithMessage(DomainExceptionMessage.InvalidOrderItemUnit);
    }
}
