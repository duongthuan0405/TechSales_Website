using System.Text.Json.Serialization;

namespace ReviewNotificationModule.Presentation.DTOs;

public sealed record UpdateMyReviewRequest(
    [property: JsonNumberHandling(JsonNumberHandling.Strict)] int Rating, string? Comment);
