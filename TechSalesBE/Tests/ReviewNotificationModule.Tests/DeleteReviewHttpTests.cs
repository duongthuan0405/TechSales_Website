using Microsoft.Extensions.DependencyInjection;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace ReviewNotificationModule.Tests;

public sealed class DeleteReviewHttpTests : ReviewHttpTestBase
{
    [Fact]
    public async Task DeletingVisibleAndHiddenReviewsPreservesTheirDataAndRemovesPublicRatings()
    {
        Guid product = Guid.NewGuid();
        Guid visible = Guid.NewGuid();
        Guid hidden = Guid.NewGuid();
        Guid reply = Guid.NewGuid();
        DateTimeOffset createdAt = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        await AddReviewAsync(visible, Viewer, product, 5, "VISIBLE", createdAt);
        await AddReviewAsync(hidden, Staff, product, 2, "HIDDEN", createdAt);
        await AddReviewAsync(Guid.NewGuid(), Guid.NewGuid(), product, 3, "VISIBLE", createdAt);
        await AddReplyAsync(reply, visible, Staff, "Existing reply", createdAt);
        Assert.Equal(4m, (await GetPageAsync(product)).GetProperty("averageRating").GetDecimal());

        using HttpResponseMessage deletedVisible = await DeleteReviewAsync(visible, "Staff");
        using HttpResponseMessage deletedHidden = await DeleteReviewAsync(hidden, "Business Admin");
        Assert.Equal(HttpStatusCode.OK, deletedVisible.StatusCode);
        Assert.Equal(HttpStatusCode.OK, deletedHidden.StatusCode);
        JsonElement result = await deletedVisible.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("The review is deleted.", result.GetProperty("message").GetString());
        Assert.Equal("DELETED", result.GetProperty("data").GetProperty("status").GetString());

        JsonElement managed = await ReadManagementPageAsync(product, "?status=DELETED");
        Assert.Equal(2, managed.GetProperty("totalCount").GetInt32());
        JsonElement item = Assert.Single(managed.GetProperty("items").EnumerateArray(),
            review => review.GetProperty("id").GetGuid() == visible);
        Assert.Equal(Viewer, item.GetProperty("userId").GetGuid());
        Assert.Equal(5, item.GetProperty("rating").GetInt32());
        Assert.Equal("Review comment", item.GetProperty("comment").GetString());
        Assert.Equal(createdAt, item.GetProperty("createdAt").GetDateTimeOffset());
        Assert.Equal(reply, item.GetProperty("responses")[0].GetProperty("id").GetGuid());
        DateTimeOffset updatedAt = item.GetProperty("updatedAt").GetDateTimeOffset();
        Assert.True(updatedAt > createdAt);

        using HttpResponseMessage repeated = await DeleteReviewAsync(visible, "Technical Admin");
        Assert.Equal(HttpStatusCode.OK, repeated.StatusCode);
        JsonElement repeatedBody = await repeated.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(updatedAt, repeatedBody.GetProperty("data").GetProperty("updatedAt").GetDateTimeOffset());

        JsonElement publicPage = await GetPageAsync(product);
        Assert.Equal(1, publicPage.GetProperty("totalCount").GetInt32());
        Assert.Equal(3m, publicPage.GetProperty("averageRating").GetDecimal());
        Assert.DoesNotContain(visible, ReadIds(publicPage));
        await using AsyncServiceScope scope = App.Services.CreateAsyncScope();
        var ratings = scope.ServiceProvider.GetRequiredService<ReviewNotificationModule.Contracts.IProductRatings>();
        var snapshot = Assert.Single(await ratings.GetRatingsAsync(CancellationToken.None));
        Assert.Equal(1, snapshot.ReviewCount);
        Assert.Equal(3d, snapshot.AverageRating);

        using HttpResponseMessage show = await ShowAsync(visible, "Staff");
        Assert.Equal(HttpStatusCode.Conflict, show.StatusCode);
        using var duplicate = new HttpRequestMessage(HttpMethod.Post, "/api/reviews");
        duplicate.Headers.Authorization = CreateAuthorization(Viewer, "Customer");
        duplicate.Content = JsonContent.Create(new { productId = product, rating = 5 });
        using HttpResponseMessage duplicateResponse = await Client.SendAsync(duplicate);
        Assert.Equal(HttpStatusCode.Conflict, duplicateResponse.StatusCode);
    }

    [Fact]
    public async Task DeleteRejectsUnauthorizedMissingAndInvalidReviews()
    {
        Guid product = Guid.NewGuid();
        Guid visible = Guid.NewGuid();
        Guid unknown = Guid.NewGuid();
        DateTimeOffset now = DateTimeOffset.UtcNow;
        await AddReviewAsync(visible, Viewer, product, 5, "VISIBLE", now);
        await AddReviewAsync(unknown, Staff, product, 4, null, now);

        (Guid Id, string? Role, HttpStatusCode Status)[] cases =
        [
            (visible, null, HttpStatusCode.Unauthorized),
            (visible, "Customer", HttpStatusCode.Forbidden),
            (Guid.Empty, "Staff", HttpStatusCode.BadRequest),
            (Guid.NewGuid(), "Staff", HttpStatusCode.NotFound),
            (unknown, "Staff", HttpStatusCode.Conflict)
        ];
        foreach (var testCase in cases)
        {
            using HttpResponseMessage response = await DeleteReviewAsync(testCase.Id, testCase.Role);
            Assert.Equal(testCase.Status, response.StatusCode);
        }

        JsonElement page = await ReadManagementPageAsync(product, "");
        Dictionary<Guid, JsonElement> rows = page.GetProperty("items").EnumerateArray()
            .ToDictionary(review => review.GetProperty("id").GetGuid());
        Assert.Equal("VISIBLE", rows[visible].GetProperty("status").GetString());
        Assert.Equal(JsonValueKind.Null, rows[unknown].GetProperty("status").ValueKind);
        Assert.All(rows.Values, review => Assert.Equal(JsonValueKind.Null, review.GetProperty("updatedAt").ValueKind));
    }

    [Fact]
    public async Task DeleteHandlesModerationBetweenReadAndWrite()
    {
        Guid product = Guid.NewGuid();
        Guid deleted = Guid.NewGuid();
        Guid hidden = Guid.NewGuid();
        DateTimeOffset earlierUpdate = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        await AddReviewAsync(deleted, Viewer, product, 2, "VISIBLE", earlierUpdate);
        await AddReviewAsync(hidden, Staff, product, 3, "VISIBLE", earlierUpdate);
        await ExecuteAsync($"""UPDATE "Review" SET "UpdatedAt" = {ToTestTimestamp(earlierUpdate)} WHERE "Id" = {deleted}""");

        Moderation.ReviewIdToModerate = deleted;
        Moderation.TargetStatus = "DELETED";
        using HttpResponseMessage retry = await DeleteReviewAsync(deleted, "Staff");
        Assert.Equal(HttpStatusCode.OK, retry.StatusCode);
        JsonElement body = await retry.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(earlierUpdate, body.GetProperty("data").GetProperty("updatedAt").GetDateTimeOffset());

        Moderation.ReviewIdToModerate = hidden;
        Moderation.TargetStatus = "HIDDEN";
        using HttpResponseMessage conflict = await DeleteReviewAsync(hidden, "Staff");
        Assert.Equal(HttpStatusCode.Conflict, conflict.StatusCode);
        JsonElement managed = Assert.Single((await ReadManagementPageAsync(product, "?status=HIDDEN"))
            .GetProperty("items").EnumerateArray());
        Assert.Equal(hidden, managed.GetProperty("id").GetGuid());
        Assert.Equal(JsonValueKind.Null, managed.GetProperty("updatedAt").ValueKind);
    }
}
