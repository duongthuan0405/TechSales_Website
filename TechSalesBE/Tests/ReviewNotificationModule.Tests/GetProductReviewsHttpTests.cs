using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace ReviewNotificationModule.Tests;

public sealed class GetProductReviewsHttpTests : ReviewHttpTestBase
{
    [Fact]
    public async Task FiltersBeforePagingAndUsesStableOrderingForTiedAndMissingTimestamps()
    {
        Guid product = Guid.NewGuid();
        DateTimeOffset sameTime = DateTimeOffset.UtcNow;
        Guid first = Guid.Parse("00000000-0000-0000-0000-000000000001");
        Guid second = Guid.Parse("00000000-0000-0000-0000-000000000002");
        Guid undated = Guid.NewGuid();
        await AddReviewAsync(second, Guid.NewGuid(), product, 4, "VISIBLE", sameTime);
        await AddReviewAsync(first, Guid.NewGuid(), product, 2, "VISIBLE", sameTime);
        await AddReviewAsync(undated, Guid.NewGuid(), product, 3, "VISIBLE", null);
        await AddReviewAsync(Guid.NewGuid(), Viewer, product, 5, "HIDDEN", sameTime.AddDays(1));
        await AddReviewAsync(Guid.NewGuid(), Guid.NewGuid(), product, 5, "DELETED", sameTime.AddDays(1));
        await AddReviewAsync(Guid.NewGuid(), Guid.NewGuid(), product, 5, null, sameTime.AddDays(1));
        await AddReviewAsync(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), 5, "VISIBLE", sameTime.AddDays(1));

        JsonElement page = await GetPageAsync(product, "?pageSize=2", Viewer);
        Assert.Equal(new[] { first, second }, ReadIds(page));
        Assert.Equal(3, page.GetProperty("totalCount").GetInt32());
        Assert.Equal(3m, page.GetProperty("averageRating").GetDecimal());
        Assert.Equal(1, page.GetProperty("pageNumber").GetInt32());
        Assert.Equal(2, page.GetProperty("pageSize").GetInt32());
        JsonElement secondPage = await GetPageAsync(product, "?pageNumber=2&pageSize=2");
        Assert.Equal(undated, Assert.Single(ReadIds(secondPage)));
        Assert.Equal(JsonValueKind.Null, secondPage.GetProperty("items")[0].GetProperty("createdAt").ValueKind);
    }

    [Fact]
    public async Task PinsOnlyTheJwtOwnersReviewBeforePagination()
    {
        Guid product = Guid.NewGuid();
        Guid ownReview = Guid.NewGuid();
        Guid newest = Guid.NewGuid();
        Guid otherAuthor = Guid.NewGuid();
        DateTimeOffset now = DateTimeOffset.UtcNow;
        await AddReviewAsync(ownReview, Viewer, product, 3, "VISIBLE", now.AddDays(-1));
        await AddReviewAsync(newest, otherAuthor, product, 5, "VISIBLE", now);

        JsonElement anonymous = await GetPageAsync(product, $"?pageSize=1&viewerId={Viewer}");
        Assert.Equal(newest, Assert.Single(ReadIds(anonymous)));
        Assert.False(anonymous.GetProperty("items")[0].GetProperty("isMine").GetBoolean());
        JsonElement authenticated = await GetPageAsync(product, $"?pageSize=1&userId={otherAuthor}", Viewer);
        Assert.Equal(ownReview, Assert.Single(ReadIds(authenticated)));
        Assert.True(authenticated.GetProperty("items")[0].GetProperty("isMine").GetBoolean());
        JsonElement second = await GetPageAsync(product, "?pageNumber=2&pageSize=1", Viewer);
        Assert.Equal(newest, Assert.Single(ReadIds(second)));
        Assert.False(second.GetProperty("items")[0].GetProperty("isMine").GetBoolean());
        Assert.Equal(2, authenticated.GetProperty("totalCount").GetInt32());
    }

    [Fact]
    public async Task ReturnsPublicProfilesAndMultipleResponsesWithFallbacks()
    {
        Guid product = Guid.NewGuid();
        Guid review = Guid.NewGuid();
        Guid firstResponse = Guid.NewGuid();
        Guid secondResponse = Guid.NewGuid();
        DateTimeOffset now = DateTimeOffset.UtcNow;
        await AddReviewAsync(review, Viewer, product, 4, "VISIBLE", now);
        await AddReviewAsync(Guid.NewGuid(), Guid.NewGuid(), product, 3, "VISIBLE", now.AddDays(-1));
        await AddReplyAsync(secondResponse, review, Guid.NewGuid(), "Thank you", now.AddHours(2));
        await AddReplyAsync(firstResponse, review, Staff, "We have received your feedback", now.AddHours(1));

        JsonElement page = await GetPageAsync(product);
        JsonElement item = page.GetProperty("items")[0];
        Assert.Equal(review, item.GetProperty("id").GetGuid());
        Assert.Equal(4, item.GetProperty("rating").GetInt32());
        Assert.Equal("Review comment", item.GetProperty("comment").GetString());
        JsonElement author = item.GetProperty("profile");
        Assert.Equal("Test Customer", author.GetProperty("fullName").GetString());
        Assert.Equal("https://example.test/customer.png", author.GetProperty("avatarUrl").GetString());
        Assert.False(author.TryGetProperty("email", out _));
        Assert.False(author.TryGetProperty("phone", out _));
        JsonElement replies = item.GetProperty("responses");
        Assert.Equal(2, replies.GetArrayLength());
        Assert.Equal(firstResponse, replies[0].GetProperty("id").GetGuid());
        Assert.Equal("Test Staff Member", replies[0].GetProperty("userName").GetString());
        Assert.Equal("https://example.test/staff.png", replies[0].GetProperty("avatarUrl").GetString());
        Assert.Equal("We have received your feedback", replies[0].GetProperty("content").GetString());
        Assert.Equal(secondResponse, replies[1].GetProperty("id").GetGuid());
        Assert.Equal("Staff member", replies[1].GetProperty("userName").GetString());
        Assert.Equal(JsonValueKind.Null, replies[1].GetProperty("avatarUrl").ValueKind);
        JsonElement fallback = page.GetProperty("items")[1];
        Assert.Equal("Customer", fallback.GetProperty("profile").GetProperty("fullName").GetString());
        Assert.Empty(fallback.GetProperty("responses").EnumerateArray());
    }

    [Fact]
    public async Task ReturnsEmptyPagesAndRejectsInvalidRequests()
    {
        Guid product = Guid.NewGuid();
        JsonElement empty = await GetPageAsync(product);
        Assert.Empty(ReadIds(empty));
        Assert.Equal(0, empty.GetProperty("totalCount").GetInt32());
        Assert.Equal(0m, empty.GetProperty("averageRating").GetDecimal());
        Assert.Equal(10, empty.GetProperty("pageSize").GetInt32());
        await AddReviewAsync(Guid.NewGuid(), Viewer, product, 4, "VISIBLE", DateTimeOffset.UtcNow);
        JsonElement beyondEnd = await GetPageAsync(product, "?pageNumber=2");
        Assert.Empty(ReadIds(beyondEnd));
        Assert.Equal(1, beyondEnd.GetProperty("totalCount").GetInt32());

        foreach (string url in new[]
        {
            $"/api/reviews/product/{Guid.Empty}",
            $"/api/reviews/product/{product}?pageNumber=0",
            $"/api/reviews/product/{product}?pageNumber=21474837",
            $"/api/reviews/product/{product}?pageSize=101",
            $"/api/reviews/product/{product}?pageSize=abc"
        })
        {
            using HttpResponseMessage response = await Client.GetAsync(url);
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            JsonElement error = await response.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal("BAD_REQUEST", error.GetProperty("code").GetString());
        }
        using HttpResponseMessage invalidRoute = await Client.GetAsync("/api/reviews/product/not-guid");
        Assert.Equal(HttpStatusCode.NotFound, invalidRoute.StatusCode);
    }
}
