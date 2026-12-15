using FluentValidation;
using OrderingModule.Application.Exceptions;
using OrderingModule.Domain.Rules;

namespace OrderingModule.Application.UseCases.Orders.GetMyOrders;

internal sealed class GetMyOrders_UCInput_Validator : AbstractValidator<GetMyOrders_UCInput>
{
    public GetMyOrders_UCInput_Validator()
    {
        RuleFor(input => input.CustomerId).Must(OrderReadRules.IsValidId).WithMessage(BusinessExceptionMessage.InvalidCustomerId);
        RuleFor(input => input.Status).Must(OrderReadRules.IsValidStatus).WithMessage(BusinessExceptionMessage.InvalidStatus);
        RuleFor(input => input.PageNumber).Must(OrderReadRules.IsValidPageNumber).WithMessage(BusinessExceptionMessage.InvalidPageNumber);
        RuleFor(input => input.PageSize).Must(OrderReadRules.IsValidPageSize).WithMessage(BusinessExceptionMessage.InvalidPageSize);
        RuleFor(input => input).Must(input => OrderReadRules.IsValidPagination(input.PageNumber, input.PageSize))
            .WithMessage(BusinessExceptionMessage.InvalidPagination);
    }
}
