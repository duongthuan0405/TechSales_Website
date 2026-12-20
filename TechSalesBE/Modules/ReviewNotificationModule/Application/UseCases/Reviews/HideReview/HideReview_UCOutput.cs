using System.Text.Json.Serialization;
namespace ReviewNotificationModule.Application.UseCases.Reviews.HideReview;

internal sealed record HideReview_UCOutput(Guid Id, string Status, DateTimeOffset? UpdatedAt,
    [property: JsonIgnore] bool Changed = false);
