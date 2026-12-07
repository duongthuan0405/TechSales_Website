using FluentValidation;
using OrderingModule.Application.Exceptions;
using OrderingModule.Domain.Rules;

namespace OrderingModule.Application.UseCases.Orders.GetOrdersForManagement;

internal sealed class GetOrdersForManagement_UCInput_Validator : AbstractValidator<GetOrdersForManagement_UCInput>
{
    public GetOrdersForManagement_UCInput_Validator()
    {
        RuleFor(input => input.OrderId).Must(OrderReadRules.IsValidOptionalId).WithMessage(BusinessExceptionMessage.InvalidOrderId);
        RuleFor(input => input.CustomerId).Must(OrderReadRules.IsValidOptionalId).WithMessage(BusinessExceptionMessage.InvalidCustomerId);
        RuleFor(input => input.Status).Must(OrderReadRules.IsValidStatus).WithMessage(BusinessExceptionMessage.InvalidStatus);
        RuleFor(input => input.PageNumber).Must(OrderReadRules.IsValidPageNumber).WithMessage(BusinessExceptionMessage.InvalidPageNumber);
        RuleFor(input => input.PageSize).Must(OrderReadRules.IsValidPageSize).WithMessage(BusinessExceptionMessage.InvalidPageSize);
        RuleFor(input => input).Must(input => OrderReadRules.IsValidPagination(input.PageNumber, input.PageSize))
            .WithMessage(BusinessExceptionMessage.InvalidPagination);
        RuleFor(input => input).Must(input => OrderReadRules.IsValidRange(input.From, input.To))
            .WithMessage(BusinessExceptionMessage.InvalidDateRange);
    }
}
