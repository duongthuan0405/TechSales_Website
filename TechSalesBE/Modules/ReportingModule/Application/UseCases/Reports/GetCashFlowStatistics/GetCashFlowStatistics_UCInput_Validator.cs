using FluentValidation;
using ReportingModule.Application.Exceptions;
using ReportingModule.Domain.ValueObjects;

namespace ReportingModule.Application.UseCases.Reports.GetCashFlowStatistics;

internal sealed class GetCashFlowStatistics_UCInput_Validator : AbstractValidator<GetCashFlowStatistics_UCInput>
{
    public GetCashFlowStatistics_UCInput_Validator()
    {
        RuleFor(input => input.FromDate)
            .Must(value => ReportPeriod.TryParseDate(value, out _))
            .WithMessage(BusinessExceptionMessage.InvalidReportDate);

        RuleFor(input => input.ToDate)
            .Cascade(CascadeMode.Stop)
            .Must(value => ReportPeriod.TryParseDate(value, out _))
            .WithMessage(BusinessExceptionMessage.InvalidReportDate)
            .Must((input, value) => !ReportPeriod.TryParseDate(input.FromDate, out DateOnly fromDate)
                || ReportPeriod.ParseDate(value) >= fromDate)
            .WithMessage(BusinessExceptionMessage.InvalidDateRange);
    }
}
