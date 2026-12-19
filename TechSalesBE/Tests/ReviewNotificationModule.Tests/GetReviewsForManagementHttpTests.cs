using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace ReviewNotificationModule.Tests;

public sealed class GetReviewsForManagementHttpTests : ReviewHttpTestBase
{
    [Fact]
    public async Task ManagementCanPageAllProductsNewestFirstAndFilterAcrossProducts()
    {
        Guid firstProduct = Guid.NewGuid();
        Guid secondProduct = Guid.NewGuid();
        Guid oldest = Guid.NewGuid();
        Guid newest = Guid.NewGuid();
        DateTimeOffset now = DateTimeOffset.UtcNow;
        await AddReviewAsync(oldest, Guid.NewGuid(), firstProduct, 5, "VISIBLE", now.AddDays(-2));
        await AddReviewAsync(Guid.NewGuid(), Guid.NewGuid(), secondProduct, 2, "HIDDEN", now.AddDays(-1));
        await AddReviewAsync(newest, Guid.NewGuid(), secondProduct, 5, "VISIBLE", now);

        async Task<JsonElement> ReadAllAsync(string query)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, $"/api/reviews/management{query}");
            request.Headers.Authorization = CreateAuthorization(Staff, "Staff");
            using HttpResponseMessage response = await Client.SendAsync(request);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("data");
        }

        JsonElement all = await ReadAllAsync("?pageSize=2");
        Assert.Equal(3, all.GetProperty("totalCount").GetInt32());
        Assert.Equal(newest, all.GetProperty("items")[0].GetProperty("id").GetGuid());
        Assert.Equal(secondProduct, all.GetProperty("items")[0].GetProperty("productId").GetGuid());
        JsonElement next = await ReadAllAsync("?pageSize=2&pageNumber=2");
        Assert.Equal(oldest, next.GetProperty("items")[0].GetProperty("id").GetGuid());

        JsonElement filtered = await ReadAllAsync("?status=VISIBLE&rating=5");
        Assert.Equal(2, filtered.GetProperty("totalCount").GetInt32());
        Assert.Equal(new[] { newest, oldest }, ReadIds(filtered));
    }

    [Fact]
    public async Task ManagementReviewsRequireAnAuthorizedRoleAndValidateFilters()
    {
        Guid product = Guid.NewGuid();
        foreach (string role in new[] { "Staff", "Business Admin", "Technical Admin" })
        {
            using HttpResponseMessage allowed = await GetManagementAsync(product, "", role);
            Assert.Equal(HttpStatusCode.OK, allowed.StatusCode);
        }

        using HttpResponseMessage anonymous = await GetManagementAsync(product, "", null);
        using HttpResponseMessage customer = await GetManagementAsync(product, "", "Customer");
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, customer.StatusCode);

        foreach (string query in new[] { "?status=unknown", "?status=1", "?status=VISIBLE,HIDDEN", "?rating=0",
            "?rating=6", "?rating=no", "?pageNumber=0", "?pageSize=101" })
        {
            using HttpResponseMessage invalid = await GetManagementAsync(product, query, "Staff");
            Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        }
        using HttpResponseMessage emptyId = await GetManagementAsync(Guid.Empty, "", "Staff");
        Assert.Equal(HttpStatusCode.BadRequest, emptyId.StatusCode);
    }

    [Fact]
    public async Task ManagementReviewsFilterBeforePagingAndReturnModerationDetails()
    {
        Guid product = Guid.NewGuid();
        Guid hiddenFirst = Guid.Parse("00000000-0000-0000-0000-000000000001");
        Guid hiddenSecond = Guid.Parse("00000000-0000-0000-0000-000000000002");
        Guid deleted = Guid.NewGuid();
        Guid undated = Guid.NewGuid();
        Guid responseId = Guid.NewGuid();
        DateTimeOffset time = DateTimeOffset.UtcNow;
        await AddReviewAsync(hiddenSecond, Guid.NewGuid(), product, 4, "HIDDEN", time);
        await AddReviewAsync(hiddenFirst, Viewer, product, 4, "HIDDEN", time);
        await AddReviewAsync(Guid.NewGuid(), Guid.NewGuid(), product, 2, "HIDDEN", time.AddDays(1));
        await AddReviewAsync(deleted, Guid.NewGuid(), product, 4, "DELETED", time.AddDays(2));
        await AddReviewAsync(Guid.NewGuid(), Guid.NewGuid(), product, 5, "VISIBLE", time.AddDays(3));
        await AddReviewAsync(undated, Guid.NewGuid(), product, 3, null, null);
        await AddReviewAsync(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), 4, "HIDDEN", time.AddDays(4));
        await AddReplyAsync(responseId, hiddenFirst, Staff, "Moderation reply", time);

        JsonElement all = await ReadManagementPageAsync(product, "");
        Assert.Equal(6, all.GetProperty("totalCount").GetInt32());
        Assert.Equal(undated, all.GetProperty("items")[5].GetProperty("id").GetGuid());
        Assert.Equal(JsonValueKind.Null, all.GetProperty("items")[5].GetProperty("status").ValueKind);
        Assert.Contains(deleted, ReadIds(all));

        const string filter = "?status=hidden&rating=4&pageSize=1";
        JsonElement firstPage = await ReadManagementPageAsync(product, filter);
        Assert.Equal(2, firstPage.GetProperty("totalCount").GetInt32());
        JsonElement item = firstPage.GetProperty("items").EnumerateArray().Single();
        Assert.Equal(hiddenFirst, item.GetProperty("id").GetGuid());
        Assert.Equal(Viewer, item.GetProperty("userId").GetGuid());
        Assert.Equal("Test Customer", item.GetProperty("userName").GetString());
        Assert.Equal("HIDDEN", item.GetProperty("status").GetString());
        Assert.Equal("Review comment", item.GetProperty("comment").GetString());
        JsonElement reply = item.GetProperty("responses").EnumerateArray().Single();
        Assert.Equal(responseId, reply.GetProperty("id").GetGuid());
        Assert.Equal("Test Staff Member", reply.GetProperty("userName").GetString());
        Assert.Equal("Moderation reply", reply.GetProperty("content").GetString());

        JsonElement secondPage = await ReadManagementPageAsync(product, filter + "&pageNumber=2");
        Assert.Equal(hiddenSecond, Assert.Single(ReadIds(secondPage)));
        JsonElement pastEnd = await ReadManagementPageAsync(product, filter + "&pageNumber=3");
        Assert.Empty(ReadIds(pastEnd));
        Assert.Equal(2, pastEnd.GetProperty("totalCount").GetInt32());
        Assert.DoesNotContain(hiddenFirst, ReadIds(await GetPageAsync(product)));
    }
}
