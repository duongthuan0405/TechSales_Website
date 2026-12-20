using System.Text.Json.Serialization;
namespace ReviewNotificationModule.Application.UseCases.Reviews.ShowReview;

internal sealed record ShowReview_UCOutput(Guid Id, string Status, DateTimeOffset? UpdatedAt,
    [property: JsonIgnore] bool Changed = false);
