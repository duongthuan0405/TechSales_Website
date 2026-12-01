using Microsoft.Extensions.DependencyInjection;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace ReviewNotificationModule.Tests;

public sealed class ShowReviewHttpTests : ReviewHttpTestBase
{
    [Fact]
    public async Task ShowingRestoresPublicResultsAndRatingsWithoutChangingContent()
    {
        Guid product = Guid.NewGuid();
        Guid review = Guid.NewGuid();
        Guid reply = Guid.NewGuid();
        DateTimeOffset createdAt = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        await AddReviewAsync(review, Viewer, product, 5, "HIDDEN", createdAt);
        await AddReviewAsync(Guid.NewGuid(), Guid.NewGuid(), product, 3, "VISIBLE", createdAt);
        await AddReplyAsync(reply, review, Staff, "Existing reply", createdAt);
        Assert.Equal(3m, (await GetPageAsync(product)).GetProperty("averageRating").GetDecimal());

        using HttpResponseMessage first = await ShowAsync(review, "Staff");
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        JsonElement firstBody = await first.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("The review is visible.", firstBody.GetProperty("message").GetString());
        JsonElement firstData = firstBody.GetProperty("data");
        Assert.Equal(review, firstData.GetProperty("id").GetGuid());
        Assert.Equal("VISIBLE", firstData.GetProperty("status").GetString());
        Assert.True(firstData.GetProperty("updatedAt").GetDateTimeOffset() > createdAt);

        JsonElement page = await GetPageAsync(product);
        Assert.Equal(2, page.GetProperty("totalCount").GetInt32());
        Assert.Equal(4m, page.GetProperty("averageRating").GetDecimal());
        JsonElement item = Assert.Single(page.GetProperty("items").EnumerateArray(),
            entry => entry.GetProperty("id").GetGuid() == review);
        Assert.Equal(5, item.GetProperty("rating").GetInt32());
        Assert.Equal("Review comment", item.GetProperty("comment").GetString());
        Assert.Equal(createdAt, item.GetProperty("createdAt").GetDateTimeOffset());
        Assert.Equal(reply, item.GetProperty("responses")[0].GetProperty("id").GetGuid());
        DateTimeOffset savedUpdatedAt = item.GetProperty("updatedAt").GetDateTimeOffset();

        foreach (string role in new[] { "Business Admin", "Technical Admin" })
        {
            using HttpResponseMessage repeated = await ShowAsync(review, role);
            Assert.Equal(HttpStatusCode.OK, repeated.StatusCode);
            JsonElement body = await repeated.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal(savedUpdatedAt, body.GetProperty("data").GetProperty("updatedAt").GetDateTimeOffset());
        }

        await using AsyncServiceScope scope = App.Services.CreateAsyncScope();
        var ratings = scope.ServiceProvider.GetRequiredService<ReviewNotificationModule.Contracts.IProductRatings>();
        var snapshot = Assert.Single(await ratings.GetRatingsAsync(CancellationToken.None));
        Assert.Equal(4d, snapshot.AverageRating);
        Assert.Equal(2, snapshot.ReviewCount);
    }

    [Fact]
    public async Task ShowRejectsUnauthorizedMissingAndIneligibleReviews()
    {
        Guid product = Guid.NewGuid();
        Guid hidden = Guid.NewGuid();
        Guid deleted = Guid.NewGuid();
        Guid unknownStatus = Guid.NewGuid();
        DateTimeOffset now = DateTimeOffset.UtcNow;
        await AddReviewAsync(hidden, Viewer, product, 5, "HIDDEN", now);
        await AddReviewAsync(deleted, Guid.NewGuid(), product, 4, "DELETED", now);
        await AddReviewAsync(unknownStatus, Guid.NewGuid(), product, 3, null, now);

        (Guid Id, string? Role, HttpStatusCode Status)[] cases =
        [
            (hidden, null, HttpStatusCode.Unauthorized),
            (hidden, "Customer", HttpStatusCode.Forbidden),
            (Guid.Empty, "Staff", HttpStatusCode.BadRequest),
            (Guid.NewGuid(), "Staff", HttpStatusCode.NotFound),
            (deleted, "Staff", HttpStatusCode.Conflict),
            (unknownStatus, "Staff", HttpStatusCode.Conflict)
        ];
        foreach (var testCase in cases)
        {
            using HttpResponseMessage response = await ShowAsync(testCase.Id, testCase.Role);
            Assert.Equal(testCase.Status, response.StatusCode);
        }

        JsonElement management = await ReadManagementPageAsync(product, "");
        Dictionary<Guid, JsonElement> rows = management.GetProperty("items").EnumerateArray()
            .ToDictionary(row => row.GetProperty("id").GetGuid());
        Assert.Equal("HIDDEN", rows[hidden].GetProperty("status").GetString());
        Assert.Equal("DELETED", rows[deleted].GetProperty("status").GetString());
        Assert.Equal(JsonValueKind.Null, rows[unknownStatus].GetProperty("status").ValueKind);
        Assert.All(rows.Values, row => Assert.Equal(JsonValueKind.Null, row.GetProperty("updatedAt").ValueKind));
    }

    [Fact]
    public async Task ShowHandlesModerationBetweenReadAndWrite()
    {
        Guid product = Guid.NewGuid();
        Guid shown = Guid.NewGuid();
        Guid deleted = Guid.NewGuid();
        DateTimeOffset previousUpdate = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        await AddReviewAsync(shown, Viewer, product, 2, "HIDDEN", previousUpdate);
        await AddReviewAsync(deleted, Staff, product, 3, "HIDDEN", previousUpdate);
        await ExecuteAsync($"""UPDATE "Review" SET "UpdatedAt" = {ToTestTimestamp(previousUpdate)} WHERE "Id" = {shown}""");

        Moderation.ReviewIdToModerate = shown;
        Moderation.TargetStatus = "VISIBLE";
        using HttpResponseMessage retry = await ShowAsync(shown, "Staff");
        Assert.Equal(HttpStatusCode.OK, retry.StatusCode);
        JsonElement body = await retry.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(previousUpdate, body.GetProperty("data").GetProperty("updatedAt").GetDateTimeOffset());

        Moderation.ReviewIdToModerate = deleted;
        Moderation.TargetStatus = "DELETED";
        using HttpResponseMessage conflict = await ShowAsync(deleted, "Staff");
        Assert.Equal(HttpStatusCode.Conflict, conflict.StatusCode);
        JsonElement error = await conflict.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("The review changed before it could be shown.", error.GetProperty("message").GetString());
        JsonElement managed = (await ReadManagementPageAsync(product, "?status=DELETED")).GetProperty("items")[0];
        Assert.Equal(deleted, managed.GetProperty("id").GetGuid());
        Assert.Equal(JsonValueKind.Null, managed.GetProperty("updatedAt").ValueKind);
    }
}
