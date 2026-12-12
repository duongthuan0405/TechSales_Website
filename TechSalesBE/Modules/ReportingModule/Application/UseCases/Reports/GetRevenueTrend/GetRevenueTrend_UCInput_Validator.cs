using FluentValidation;
using ReportingModule.Application.Exceptions;
using ReportingModule.Domain.ValueObjects;

namespace ReportingModule.Application.UseCases.Reports.GetRevenueTrend;

internal sealed class GetRevenueTrend_UCInput_Validator : AbstractValidator<GetRevenueTrend_UCInput>
{
    public GetRevenueTrend_UCInput_Validator()
    {
        RuleFor(input => input.FromDate)
            .Must(value => ReportPeriod.TryParseDate(value, out _))
            .WithMessage(BusinessExceptionMessage.InvalidReportDate);

        RuleFor(input => input.ToDate)
            .Cascade(CascadeMode.Stop)
            .Must(value => ReportPeriod.TryParseDate(value, out _))
            .WithMessage(BusinessExceptionMessage.InvalidReportDate)
            .Must((input, value) => ReportPeriod.HasOrderedDates(input.FromDate, value))
            .WithMessage(BusinessExceptionMessage.InvalidDateRange);

        RuleFor(input => input.GroupBy)
            .Must(value => value is null or "DAY" or "MONTH" or "YEAR")
            .WithMessage(BusinessExceptionMessage.InvalidRevenueGrouping);
    }
}
