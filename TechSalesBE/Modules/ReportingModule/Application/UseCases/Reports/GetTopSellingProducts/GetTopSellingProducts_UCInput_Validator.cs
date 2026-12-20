using FluentValidation;
using ReportingModule.Domain.Constants;
using ReportingModule.Application.Exceptions;
using ReportingModule.Domain.ValueObjects;

namespace ReportingModule.Application.UseCases.Reports.GetTopSellingProducts;

internal sealed class GetTopSellingProducts_UCInput_Validator : AbstractValidator<GetTopSellingProducts_UCInput>
{
    public GetTopSellingProducts_UCInput_Validator()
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

        RuleFor(input => input.Top).InclusiveBetween(TopProductsLimits.Minimum, TopProductsLimits.Maximum)
            .WithMessage(BusinessExceptionMessage.InvalidTopProductsLimit);
    }
}
