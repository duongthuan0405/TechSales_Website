using System.Text.Json.Serialization;
namespace ReviewNotificationModule.Application.UseCases.Reviews.DeleteReview;

internal sealed record DeleteReview_UCOutput(Guid Id, string Status, DateTimeOffset? UpdatedAt,
    [property: JsonIgnore] bool Changed = false);
