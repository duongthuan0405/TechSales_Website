using Microsoft.Data.Sqlite;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace ReviewNotificationModule.Tests;

public sealed class UpdateMyReviewHttpTests : ReviewHttpTestBase
{
    [Fact]
    public async Task UpdatesOnlyReviewContentAndRefreshesPublicRatings()
    {
        Guid product = Guid.NewGuid();
        Guid review = Guid.NewGuid();
        DateTimeOffset createdAt = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        await AddReviewAsync(review, Viewer, product, 2, "VISIBLE", createdAt);

        using HttpResponseMessage response = await UpdateAsync(review, new
        {
            rating = 5, comment = (string?)null, userId = Staff, productId = Guid.NewGuid(),
            status = "DELETED", createdAt = DateTimeOffset.UtcNow, updatedAt = createdAt
        }, Viewer, "Customer");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        JsonElement body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Review updated successfully.", body.GetProperty("message").GetString());
        JsonElement data = body.GetProperty("data");
        Assert.Equal(review, data.GetProperty("id").GetGuid());
        Assert.Equal(product, data.GetProperty("productId").GetGuid());
        Assert.Equal(Viewer, data.GetProperty("userId").GetGuid());
        Assert.Equal("VISIBLE", data.GetProperty("status").GetString());
        Assert.Equal(createdAt, data.GetProperty("createdAt").GetDateTimeOffset());
        Assert.True(data.GetProperty("updatedAt").GetDateTimeOffset() > createdAt);

        JsonElement page = await GetPageAsync(product);
        Assert.Equal(1, page.GetProperty("totalCount").GetInt32());
        Assert.Equal(5m, page.GetProperty("averageRating").GetDecimal());
        Assert.Equal(JsonValueKind.Null, page.GetProperty("items")[0].GetProperty("comment").ValueKind);
    }

    [Fact]
    public async Task RejectsUnauthorizedInvalidAndNonVisibleUpdates()
    {
        Guid product = Guid.NewGuid();
        Guid review = Guid.NewGuid();
        Guid hidden = Guid.NewGuid();
        Guid deleted = Guid.NewGuid();
        DateTimeOffset now = DateTimeOffset.UtcNow;
        await AddReviewAsync(review, Viewer, product, 2, "VISIBLE", now);
        await AddReviewAsync(hidden, Viewer, Guid.NewGuid(), 2, "HIDDEN", now);
        await AddReviewAsync(deleted, Viewer, Guid.NewGuid(), 2, "DELETED", now);

        var valid = new { rating = 5 };
        (Guid Id, object Body, Guid? Viewer, string Role, HttpStatusCode Status)[] cases =
        [
            (review, valid, null, "Customer", HttpStatusCode.Unauthorized),
            (review, valid, Viewer, "Staff", HttpStatusCode.Forbidden),
            (review, valid, Staff, "Customer", HttpStatusCode.Forbidden),
            (Guid.NewGuid(), valid, Viewer, "Customer", HttpStatusCode.NotFound),
            (hidden, valid, Viewer, "Customer", HttpStatusCode.Conflict),
            (deleted, valid, Viewer, "Customer", HttpStatusCode.Conflict),
            (Guid.Empty, valid, Viewer, "Customer", HttpStatusCode.BadRequest),
            (review, new { rating = 6 }, Viewer, "Customer", HttpStatusCode.BadRequest),
            (review, new { rating = "5" }, Viewer, "Customer", HttpStatusCode.BadRequest),
            (review, new { rating = 4, comment = new string('a', 2001) }, Viewer, "Customer", HttpStatusCode.BadRequest)
        ];
        foreach (var testCase in cases)
        {
            using HttpResponseMessage response = await UpdateAsync(testCase.Id, testCase.Body, testCase.Viewer, testCase.Role);
            Assert.Equal(testCase.Status, response.StatusCode);
        }

        JsonElement page = await GetPageAsync(product);
        Assert.Equal(2m, page.GetProperty("averageRating").GetDecimal());
        Assert.Equal(JsonValueKind.Null, page.GetProperty("items")[0].GetProperty("updatedAt").ValueKind);
    }

    [Fact]
    public async Task RejectsUpdateWhenReviewIsHiddenAfterTheInitialRead()
    {
        Guid review = Guid.NewGuid();
        await AddReviewAsync(review, Viewer, Guid.NewGuid(), 2, "VISIBLE", DateTimeOffset.UtcNow);
        Moderation.ReviewIdToModerate = review;

        using HttpResponseMessage response = await UpdateAsync(review, new { rating = 5, comment = "Updated comment" },
            Viewer, "Customer");

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        JsonElement error = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("CONFLICT", error.GetProperty("code").GetString());
        Assert.Equal("The review changed before it could be updated.", error.GetProperty("message").GetString());

        await using SqliteCommand query = Database.CreateCommand();
        query.CommandText = """
            SELECT "Status", "Rating", "Comment", "UpdatedAt" FROM "Review" WHERE "Id" = $id
            """;
        query.Parameters.AddWithValue("$id", review);
        await using SqliteDataReader row = await query.ExecuteReaderAsync();
        Assert.True(await row.ReadAsync());
        Assert.Equal("HIDDEN", row.GetString(0));
        Assert.Equal(2, row.GetInt32(1));
        Assert.Equal("Review comment", row.GetString(2));
        Assert.True(await row.IsDBNullAsync(3));
    }
}
