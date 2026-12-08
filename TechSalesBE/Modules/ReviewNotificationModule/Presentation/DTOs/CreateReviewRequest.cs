using System.Text.Json.Serialization;

namespace ReviewNotificationModule.Presentation.DTOs;

public sealed record CreateReviewRequest(Guid ProductId,
    [property: JsonNumberHandling(JsonNumberHandling.Strict)] int Rating, string? Comment);
