using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace ReviewNotificationModule.Tests;

public sealed class CreateReviewResponseHttpTests : ReviewHttpTestBase
{
    [Fact]
    public async Task CreatesMultipleRepliesWithAuthenticatedAuthorAndServerFields()
    {
        Guid review = Guid.NewGuid();
        Guid product = Guid.NewGuid();
        await AddReviewAsync(review, Viewer, product, 4, "VISIBLE", DateTimeOffset.UtcNow);

        Guid spoofed = Guid.NewGuid();
        using HttpResponseMessage first = await ReplyAsync(review, new
        {
            id = spoofed, reviewId = spoofed, userId = Viewer, content = "First response",
            createdAt = DateTimeOffset.UnixEpoch, updatedAt = DateTimeOffset.UnixEpoch
        }, "Staff");

        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        JsonElement body = await first.Content.ReadFromJsonAsync<JsonElement>();
        JsonElement response = body.GetProperty("data");
        Guid firstId = response.GetProperty("id").GetGuid();
        Assert.NotEqual(Guid.Empty, firstId);
        Assert.NotEqual(spoofed, firstId);
        Assert.Equal(review, response.GetProperty("reviewId").GetGuid());
        Assert.Equal(Staff, response.GetProperty("userId").GetGuid());
        Assert.Equal("First response", response.GetProperty("content").GetString());
        Assert.True(response.GetProperty("createdAt").GetDateTimeOffset() > DateTimeOffset.UnixEpoch);
        Assert.Equal(JsonValueKind.Null, response.GetProperty("updatedAt").ValueKind);

        string boundary = string.Concat(Enumerable.Repeat("\U0001F642", 2000));
        using HttpResponseMessage second = await ReplyAsync(review, new { content = boundary }, "Business Admin");
        Assert.Equal(HttpStatusCode.Created, second.StatusCode);

        JsonElement page = await GetPageAsync(product);
        JsonElement item = Assert.Single(page.GetProperty("items").EnumerateArray());
        List<JsonElement> replies = item.GetProperty("responses").EnumerateArray().ToList();
        Assert.Equal(2, replies.Count);
        Assert.Contains(replies, reply => reply.GetProperty("id").GetGuid() == firstId);
        Assert.Contains(replies, reply => reply.GetProperty("content").GetString() == boundary);
        Assert.Equal(1, page.GetProperty("totalCount").GetInt32());
        Assert.Equal(4m, page.GetProperty("averageRating").GetDecimal());
    }

    [Fact]
    public async Task AcceptsHiddenReviewAndRejectsMissingDeletedAndUnauthorizedRequests()
    {
        Guid product = Guid.NewGuid();
        Guid hidden = Guid.NewGuid();
        Guid deleted = Guid.NewGuid();
        Guid unknown = Guid.NewGuid();
        await AddReviewAsync(hidden, Viewer, product, 5, "HIDDEN", DateTimeOffset.UtcNow);
        await AddReviewAsync(deleted, Viewer, Guid.NewGuid(), 4, "DELETED", DateTimeOffset.UtcNow);
        await AddReviewAsync(unknown, Viewer, Guid.NewGuid(), 4, null, DateTimeOffset.UtcNow);

        (Guid Id, string? Role, HttpStatusCode Status)[] cases =
        [
            (hidden, null, HttpStatusCode.Unauthorized),
            (hidden, "Customer", HttpStatusCode.Forbidden),
            (Guid.Empty, "Staff", HttpStatusCode.BadRequest),
            (Guid.NewGuid(), "Staff", HttpStatusCode.NotFound),
            (deleted, "Staff", HttpStatusCode.Conflict),
            (unknown, "Staff", HttpStatusCode.Conflict),
            (hidden, "Technical Admin", HttpStatusCode.Created)
        ];
        foreach (var testCase in cases)
        {
            using HttpResponseMessage response = await ReplyAsync(testCase.Id, new { content = "A reply" }, testCase.Role);
            Assert.Equal(testCase.Status, response.StatusCode);
        }

        Assert.Empty((await GetPageAsync(product)).GetProperty("items").EnumerateArray());
        JsonElement management = await ReadManagementPageAsync(product, "?status=HIDDEN");
        JsonElement item = Assert.Single(management.GetProperty("items").EnumerateArray());
        Assert.Single(item.GetProperty("responses").EnumerateArray());
        await using var count = Database.CreateCommand();
        count.CommandText = """SELECT COUNT(*) FROM "ReviewResponse" """;
        Assert.Equal(1L, (long)(await count.ExecuteScalarAsync())!);
    }

    [Fact]
    public async Task RejectsInvalidContentWithoutCreatingReplies()
    {
        Guid review = Guid.NewGuid();
        Guid product = Guid.NewGuid();
        await AddReviewAsync(review, Viewer, product, 4, "VISIBLE", DateTimeOffset.UtcNow);

        foreach (object body in new object[]
        {
            new { }, new { content = (string?)null }, new { content = "" }, new { content = " \t\n " },
            new { content = "invalid\0text" }, new { content = new string('x', 2001) }, new { content = 42 }
        })
        {
            using HttpResponseMessage response = await ReplyAsync(review, body, "Staff");
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }

        JsonElement item = Assert.Single((await GetPageAsync(product)).GetProperty("items").EnumerateArray());
        Assert.Empty(item.GetProperty("responses").EnumerateArray());
    }

    private async Task<HttpResponseMessage> ReplyAsync(Guid reviewId, object body, string? role)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, $"/api/reviews/{reviewId}/responses");
        request.Content = JsonContent.Create(body);
        if (role != null)
        {
            request.Headers.Authorization = CreateAuthorization(Staff, role);
        }

        return await Client.SendAsync(request);
    }
}
