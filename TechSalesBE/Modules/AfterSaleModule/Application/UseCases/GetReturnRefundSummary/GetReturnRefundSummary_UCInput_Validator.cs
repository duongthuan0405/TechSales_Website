using FluentValidation;
using AfterSaleModule.Domain.Rules;
using AfterSaleModule.Application.Exceptions;
namespace AfterSaleModule.Application.UseCases.GetReturnRefundSummary;
internal sealed class GetReturnRefundSummary_UCInput_Validator : AbstractValidator<GetReturnRefundSummary_UCInput>
{
    public GetReturnRefundSummary_UCInput_Validator()
    {
        RuleFor(input => input.TicketId).Must(ReturnTicketRules.ValidId).WithMessage(BusinessExceptionMessage.InvalidReturnId);
    }
}
