using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using ReviewNotificationModule.Contracts;
using Xunit;

namespace ReviewNotificationModule.Tests;

public sealed class ProductRatingsLifecycleTests : ReviewHttpTestBase
{
    [Fact]
    public async Task RatingsFollowReviewChangesAndExcludeResponses()
    {
        Guid product = Guid.NewGuid();
        Guid hiddenOnly = Guid.NewGuid();
        DateTimeOffset now = DateTimeOffset.UtcNow;
        await AddReviewAsync(Guid.NewGuid(), Guid.NewGuid(), product, 1, "VISIBLE", now);
        await AddReviewAsync(Guid.NewGuid(), Guid.NewGuid(), product, 2, "VISIBLE", now);
        await AddReviewAsync(Guid.NewGuid(), Guid.NewGuid(), product, 5, "DELETED", now);
        await AddReviewAsync(Guid.NewGuid(), Guid.NewGuid(), product, 5, null, now);
        await AddReviewAsync(Guid.NewGuid(), Guid.NewGuid(), hiddenOnly, 5, "HIDDEN", now);

        // Configure delivery for this account so creation runs through the public endpoint.
        App.Configuration[$"ReviewOrdersMock:DeliveredProducts:{Viewer:D}:0"] = product.ToString();
        await AssertSnapshotAsync(product, 2, 1.5);

        using var create = new HttpRequestMessage(HttpMethod.Post, "/api/reviews");
        create.Headers.Authorization = CreateAuthorization(Viewer, "Customer");
        create.Content = JsonContent.Create(new { productId = product, rating = 4 });
        using HttpResponseMessage created = await Client.SendAsync(create);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        JsonElement createdBody = await created.Content.ReadFromJsonAsync<JsonElement>();
        Guid review = createdBody.GetProperty("data").GetProperty("id").GetGuid();
        await AssertSnapshotAsync(product, 3, 7d / 3);

        using HttpResponseMessage updated = await UpdateAsync(review, new { rating = 5 }, Viewer, "Customer");
        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);
        await AssertSnapshotAsync(product, 3, 8d / 3);

        using var reply = new HttpRequestMessage(HttpMethod.Post, $"/api/reviews/{review}/responses");
        reply.Headers.Authorization = CreateAuthorization(Staff, "Staff");
        reply.Content = JsonContent.Create(new { content = "Thank you for your feedback." });
        using HttpResponseMessage replied = await Client.SendAsync(reply);
        Assert.Equal(HttpStatusCode.Created, replied.StatusCode);
        await AssertSnapshotAsync(product, 3, 8d / 3);

        using HttpResponseMessage hidden = await HideAsync(review, "Staff");
        Assert.Equal(HttpStatusCode.OK, hidden.StatusCode);
        await AssertSnapshotAsync(product, 2, 1.5);

        using HttpResponseMessage shown = await ShowAsync(review, "Staff");
        Assert.Equal(HttpStatusCode.OK, shown.StatusCode);
        await AssertSnapshotAsync(product, 3, 8d / 3);

        using HttpResponseMessage deleted = await DeleteReviewAsync(review, "Staff");
        Assert.Equal(HttpStatusCode.OK, deleted.StatusCode);
        await AssertSnapshotAsync(product, 2, 1.5);
    }

    private async Task AssertSnapshotAsync(Guid productId, int expectedCount, double expectedAverage)
    {
        await using AsyncServiceScope scope = App.Services.CreateAsyncScope();
        IProductRatings provider = scope.ServiceProvider.GetRequiredService<IProductRatings>();
        ProductRatingSnapshot snapshot = Assert.Single(await provider.GetRatingsAsync(CancellationToken.None));
        Assert.Equal(productId, snapshot.ProductId);
        Assert.Equal(expectedCount, snapshot.ReviewCount);
        Assert.Equal(expectedAverage, snapshot.AverageRating, precision: 10);
    }
}
