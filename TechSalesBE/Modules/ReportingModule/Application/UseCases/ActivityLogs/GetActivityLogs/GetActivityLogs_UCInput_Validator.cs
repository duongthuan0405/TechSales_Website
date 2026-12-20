using FluentValidation;

namespace ReportingModule.Application.UseCases.ActivityLogs.GetActivityLogs;

internal sealed class GetActivityLogs_UCInput_Validator : AbstractValidator<GetActivityLogs_UCInput>
{
    public GetActivityLogs_UCInput_Validator()
    {
        RuleFor(input => input.PageNumber).InclusiveBetween(1, 1_000_000);
        RuleFor(input => input.PageSize).InclusiveBetween(1, 100);
        RuleFor(input => input.ActorUserId).Must(id => id != Guid.Empty);
        RuleFor(input => input.EntityId).Must(id => id != Guid.Empty);
        RuleFor(input => input.Source).Must(value => value is null ||
            new[] { "USER", "SYSTEM", "GATEWAY" }.Contains(value.Trim().ToUpperInvariant()));
        RuleFor(input => input.Result).Must(value => value is null ||
            new[] { "SUCCESS", "FAILED" }.Contains(value.Trim().ToUpperInvariant()));
        RuleFor(input => input.Module).Must(value => ValidFilter(value, 50));
        RuleFor(input => input.Action).Must(value => ValidFilter(value, 100));
        RuleFor(input => input.EntityType).Must(value => ValidFilter(value, 50));
        RuleFor(input => input.To).Must((input, to) => !input.From.HasValue || !to.HasValue || input.From <= to);
    }

    private static bool ValidFilter(string? value, int max) =>
        value is null || (!string.IsNullOrWhiteSpace(value) && value.Trim().Length <= max);
}
