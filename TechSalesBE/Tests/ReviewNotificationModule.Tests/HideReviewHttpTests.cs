using Microsoft.Extensions.DependencyInjection;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace ReviewNotificationModule.Tests;

public sealed class HideReviewHttpTests : ReviewHttpTestBase
{
    [Fact]
    public async Task HidingIsIdempotentAndRemovesTheReviewFromPublicResults()
    {
        Guid product = Guid.NewGuid();
        Guid review = Guid.NewGuid();
        Guid reply = Guid.NewGuid();
        DateTimeOffset createdAt = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        await AddReviewAsync(review, Viewer, product, 5, "VISIBLE", createdAt);
        await AddReviewAsync(Guid.NewGuid(), Guid.NewGuid(), product, 3, "VISIBLE", createdAt);
        await AddReplyAsync(reply, review, Staff, "Existing reply", createdAt);
        Assert.Equal(4m, (await GetPageAsync(product)).GetProperty("averageRating").GetDecimal());

        using HttpResponseMessage first = await HideAsync(review, "Staff");
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        JsonElement firstBody = await first.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("The review is hidden.", firstBody.GetProperty("message").GetString());
        JsonElement firstData = firstBody.GetProperty("data");
        Assert.Equal(review, firstData.GetProperty("id").GetGuid());
        Assert.Equal("HIDDEN", firstData.GetProperty("status").GetString());
        Assert.True(firstData.GetProperty("updatedAt").GetDateTimeOffset() > createdAt);

        JsonElement managed = (await ReadManagementPageAsync(product, "?status=HIDDEN")).GetProperty("items")[0];
        Assert.Equal(Viewer, managed.GetProperty("userId").GetGuid());
        Assert.Equal(5, managed.GetProperty("rating").GetInt32());
        Assert.Equal("Review comment", managed.GetProperty("comment").GetString());
        Assert.Equal(createdAt, managed.GetProperty("createdAt").GetDateTimeOffset());
        Assert.Equal(reply, managed.GetProperty("responses")[0].GetProperty("id").GetGuid());
        DateTimeOffset persistedUpdatedAt = managed.GetProperty("updatedAt").GetDateTimeOffset();

        foreach (string role in new[] { "Business Admin", "Technical Admin" })
        {
            using HttpResponseMessage repeated = await HideAsync(review, role);
            Assert.Equal(HttpStatusCode.OK, repeated.StatusCode);
            JsonElement body = await repeated.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal(persistedUpdatedAt, body.GetProperty("data").GetProperty("updatedAt").GetDateTimeOffset());
        }

        JsonElement publicPage = await GetPageAsync(product);
        Assert.Equal(1, publicPage.GetProperty("totalCount").GetInt32());
        Assert.Equal(3m, publicPage.GetProperty("averageRating").GetDecimal());
        Assert.DoesNotContain(review, ReadIds(publicPage));
        await using AsyncServiceScope scope = App.Services.CreateAsyncScope();
        var ratings = scope.ServiceProvider.GetRequiredService<ReviewNotificationModule.Contracts.IProductRatings>();
        var snapshot = Assert.Single(await ratings.GetRatingsAsync(CancellationToken.None));
        Assert.Equal(3d, snapshot.AverageRating);
        Assert.Equal(1, snapshot.ReviewCount);

        using var duplicate = new HttpRequestMessage(HttpMethod.Post, "/api/reviews");
        duplicate.Headers.Authorization = CreateAuthorization(Viewer, "Customer");
        duplicate.Content = JsonContent.Create(new { productId = product, rating = 5 });
        using HttpResponseMessage duplicateResponse = await Client.SendAsync(duplicate);
        Assert.Equal(HttpStatusCode.Conflict, duplicateResponse.StatusCode);
    }

    [Fact]
    public async Task HideRejectsUnauthorizedMissingAndIneligibleReviews()
    {
        Guid product = Guid.NewGuid();
        Guid visible = Guid.NewGuid();
        Guid deleted = Guid.NewGuid();
        Guid unknownStatus = Guid.NewGuid();
        DateTimeOffset now = DateTimeOffset.UtcNow;
        await AddReviewAsync(visible, Viewer, product, 5, "VISIBLE", now);
        await AddReviewAsync(deleted, Guid.NewGuid(), product, 4, "DELETED", now);
        await AddReviewAsync(unknownStatus, Guid.NewGuid(), product, 3, null, now);

        (Guid Id, string? Role, HttpStatusCode Status)[] cases =
        [
            (visible, null, HttpStatusCode.Unauthorized),
            (visible, "Customer", HttpStatusCode.Forbidden),
            (Guid.Empty, "Staff", HttpStatusCode.BadRequest),
            (Guid.NewGuid(), "Staff", HttpStatusCode.NotFound),
            (deleted, "Staff", HttpStatusCode.Conflict),
            (unknownStatus, "Staff", HttpStatusCode.Conflict)
        ];
        foreach (var testCase in cases)
        {
            using HttpResponseMessage response = await HideAsync(testCase.Id, testCase.Role);
            Assert.Equal(testCase.Status, response.StatusCode);
        }

        JsonElement page = await ReadManagementPageAsync(product, "");
        Assert.Equal(3, page.GetProperty("totalCount").GetInt32());
        Dictionary<Guid, JsonElement> rows = page.GetProperty("items").EnumerateArray()
            .ToDictionary(row => row.GetProperty("id").GetGuid());
        Assert.Equal("VISIBLE", rows[visible].GetProperty("status").GetString());
        Assert.Equal("DELETED", rows[deleted].GetProperty("status").GetString());
        Assert.Equal(JsonValueKind.Null, rows[unknownStatus].GetProperty("status").ValueKind);
        Assert.All(rows.Values, row => Assert.Equal(JsonValueKind.Null, row.GetProperty("updatedAt").ValueKind));
    }

    [Fact]
    public async Task HideReturnsTheCurrentStateWhenAnotherRequestHidesFirst()
    {
        Guid review = Guid.NewGuid();
        Guid product = Guid.NewGuid();
        DateTimeOffset earlierUpdate = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        await AddReviewAsync(review, Viewer, product, 2, "VISIBLE", earlierUpdate);
        await ExecuteAsync($"""UPDATE "Review" SET "UpdatedAt" = {ToTestTimestamp(earlierUpdate)} WHERE "Id" = {review}""");
        Moderation.ReviewIdToModerate = review;

        using HttpResponseMessage response = await HideAsync(review, "Staff");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        JsonElement body = await response.Content.ReadFromJsonAsync<JsonElement>();
        JsonElement data = body.GetProperty("data");
        Assert.Equal("HIDDEN", data.GetProperty("status").GetString());
        Assert.Equal(earlierUpdate, data.GetProperty("updatedAt").GetDateTimeOffset());
    }
}
