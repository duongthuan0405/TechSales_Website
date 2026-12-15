using AfterSaleModule.Application.Exceptions;
using AfterSaleModule.Domain.Rules;
using FluentValidation;

namespace AfterSaleModule.Application.UseCases.GetReturnTickets;

internal sealed class GetReturnTickets_UCInput_Validator : AbstractValidator<GetReturnTickets_UCInput>
{
    public GetReturnTickets_UCInput_Validator()
    {
        RuleFor(input => input.ActorId).Must(ReturnTicketRules.ValidId).WithMessage(BusinessExceptionMessage.InvalidActorId);
        RuleFor(input => input).Must(input => ReturnTicketReadRules.ValidPagination(input.PageNumber, input.PageSize))
            .WithMessage(BusinessExceptionMessage.InvalidReturnPage);
        RuleFor(input => input.Status).Must(ReturnTicketReadRules.ValidStatus).WithMessage(BusinessExceptionMessage.InvalidReturnFilter);
        RuleFor(input => input.OrderId).Must(ReturnTicketReadRules.ValidIdFilter).WithMessage(BusinessExceptionMessage.InvalidReturnId);
        RuleFor(input => input.CustomerId).Must(ReturnTicketReadRules.ValidIdFilter).WithMessage(BusinessExceptionMessage.InvalidReturnId);
        RuleFor(input => input.ContactPhone).Must(ReturnTicketReadRules.ValidContactFilter).WithMessage(BusinessExceptionMessage.InvalidReturnFilter);
        RuleFor(input => input).Must(input => ReturnTicketReadRules.ValidDateRange(input.From, input.To))
            .WithMessage(BusinessExceptionMessage.InvalidReturnFilter);
    }
}
