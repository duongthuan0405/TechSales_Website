using System.Data.Common;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using CommonModule.Presentation.Middlewares;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using ReviewNotificationModule.Infrastructure.Persistence;
using TechSalesBE.WebAPI.Integration;
using Xunit;
using CommonRegistration = CommonModule.Presentation.ModuleRegistration.ModuleRegistration;
using ReviewRegistration = ReviewNotificationModule.Presentation.ModuleRegistration.ModuleRegistration;

namespace ModuleContracts.Tests;

public sealed class GetProductReviewsHttpTests : IAsyncLifetime
{
    private const string TokenAudience = "ProductReviewsTests";
    private readonly SqliteConnection _database = new SqliteConnection("Data Source=:memory:");
    private readonly ReviewModerationInterceptor _moderation = new ReviewModerationInterceptor();
    private readonly SymmetricSecurityKey _signingKey = new SymmetricSecurityKey(RandomNumberGenerator.GetBytes(32));
    private readonly Guid _viewer = Guid.NewGuid();
    private readonly Guid _staff = Guid.NewGuid();
    private WebApplication _app = null!;
    private HttpClient _client = null!;

    public async Task InitializeAsync()
    {
        await _database.OpenAsync();
        WebApplicationBuilder builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            EnvironmentName = Environments.Development
        });
        builder.WebHost.UseTestServer();
        builder.Logging.ClearProviders();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["REVIEWNOTIFICATION:DbConnectionString"] = "Host=unused;Database=unused",
            [$"ReviewUsersMock:Profiles:{_viewer:D}:FullName"] = "Test Customer",
            [$"ReviewUsersMock:Profiles:{_viewer:D}:AvatarUrl"] = "https://example.test/customer.png",
            [$"ReviewUsersMock:Profiles:{_viewer:D}:Email"] = "private@example.test",
            [$"ReviewUsersMock:Profiles:{_viewer:D}:Phone"] = "123456789",
            [$"ReviewUsersMock:Profiles:{_staff:D}:FullName"] = "Test Staff Member",
            [$"ReviewUsersMock:Profiles:{_staff:D}:AvatarUrl"] = "https://example.test/staff.png"
        });
        CommonRegistration.RegisterModule(builder.Services, builder.Configuration);
        ReviewRegistration.RegisterModule(builder.Services, builder.Configuration);
        IntegrationRegistration.RegisterModule(builder.Services);
        builder.Services.RemoveAll<IDbContextOptionsConfiguration<ReviewNotificationDbContext>>();
        builder.Services.AddDbContext<ReviewNotificationDbContext>(options =>
            options.UseSqlite(_database).ReplaceService<IModelCustomizer, ReviewTestModelCustomizer>()
                .AddInterceptors(_moderation));
        builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(options =>
        {
            options.MapInboundClaims = false;
            options.TokenValidationParameters = new TokenValidationParameters
            {
                ValidIssuer = TokenAudience,
                ValidAudience = TokenAudience,
                IssuerSigningKey = _signingKey,
                RoleClaimType = "role",
                ValidateIssuerSigningKey = true
            };
        });
        // Only the Review module is enabled in this test host.
        builder.Host.UseDefaultServiceProvider(options => options.ValidateOnBuild = false);
        _app = builder.Build();
        await using (AsyncServiceScope scope = _app.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<ReviewNotificationDbContext>().Database.EnsureCreatedAsync();
        }
        _app.UseMiddleware<GlobalExceptionMiddleware>();
        _app.UseAuthentication();
        _app.UseAuthorization();
        _app.MapControllers();
        await _app.StartAsync();
        _client = _app.GetTestClient();
    }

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
        await AddReviewAsync(Guid.NewGuid(), _viewer, product, 5, "HIDDEN", sameTime.AddDays(1));
        await AddReviewAsync(Guid.NewGuid(), Guid.NewGuid(), product, 5, "DELETED", sameTime.AddDays(1));
        await AddReviewAsync(Guid.NewGuid(), Guid.NewGuid(), product, 5, null, sameTime.AddDays(1));
        await AddReviewAsync(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), 5, "VISIBLE", sameTime.AddDays(1));

        JsonElement page = await GetPageAsync(product, "?pageSize=2", _viewer);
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
        await AddReviewAsync(ownReview, _viewer, product, 3, "VISIBLE", now.AddDays(-1));
        await AddReviewAsync(newest, otherAuthor, product, 5, "VISIBLE", now);

        JsonElement anonymous = await GetPageAsync(product, $"?pageSize=1&viewerId={_viewer}");
        Assert.Equal(newest, Assert.Single(ReadIds(anonymous)));
        JsonElement authenticated = await GetPageAsync(product, $"?pageSize=1&userId={otherAuthor}", _viewer);
        Assert.Equal(ownReview, Assert.Single(ReadIds(authenticated)));
        JsonElement second = await GetPageAsync(product, "?pageNumber=2&pageSize=1", _viewer);
        Assert.Equal(newest, Assert.Single(ReadIds(second)));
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
        await AddReviewAsync(review, _viewer, product, 4, "VISIBLE", now);
        await AddReviewAsync(Guid.NewGuid(), Guid.NewGuid(), product, 3, "VISIBLE", now.AddDays(-1));
        await AddReplyAsync(secondResponse, review, Guid.NewGuid(), "Thank you", now.AddHours(2));
        await AddReplyAsync(firstResponse, review, _staff, "We have received your feedback", now.AddHours(1));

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
        await AddReviewAsync(Guid.NewGuid(), _viewer, product, 4, "VISIBLE", DateTimeOffset.UtcNow);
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
            using HttpResponseMessage response = await _client.GetAsync(url);
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            JsonElement error = await response.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal("BAD_REQUEST", error.GetProperty("code").GetString());
        }
        using HttpResponseMessage invalidRoute = await _client.GetAsync("/api/reviews/product/not-guid");
        Assert.Equal(HttpStatusCode.NotFound, invalidRoute.StatusCode);
    }

    [Fact]
    public async Task UpdatesOnlyReviewContentAndRefreshesPublicRatings()
    {
        Guid product = Guid.NewGuid();
        Guid review = Guid.NewGuid();
        DateTimeOffset createdAt = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        await AddReviewAsync(review, _viewer, product, 2, "VISIBLE", createdAt);

        using HttpResponseMessage response = await UpdateAsync(review, new
        {
            rating = 5, comment = (string?)null, userId = _staff, productId = Guid.NewGuid(),
            status = "DELETED", createdAt = DateTimeOffset.UtcNow, updatedAt = createdAt
        }, _viewer, "Customer");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        JsonElement body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Review updated successfully.", body.GetProperty("message").GetString());
        JsonElement data = body.GetProperty("data");
        Assert.Equal(review, data.GetProperty("id").GetGuid());
        Assert.Equal(product, data.GetProperty("productId").GetGuid());
        Assert.Equal(_viewer, data.GetProperty("userId").GetGuid());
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
        await AddReviewAsync(review, _viewer, product, 2, "VISIBLE", now);
        await AddReviewAsync(hidden, _viewer, Guid.NewGuid(), 2, "HIDDEN", now);
        await AddReviewAsync(deleted, _viewer, Guid.NewGuid(), 2, "DELETED", now);

        var valid = new { rating = 5 };
        (Guid Id, object Body, Guid? Viewer, string Role, HttpStatusCode Status)[] cases =
        [
            (review, valid, null, "Customer", HttpStatusCode.Unauthorized),
            (review, valid, _viewer, "Staff", HttpStatusCode.Forbidden),
            (review, valid, _staff, "Customer", HttpStatusCode.Forbidden),
            (Guid.NewGuid(), valid, _viewer, "Customer", HttpStatusCode.NotFound),
            (hidden, valid, _viewer, "Customer", HttpStatusCode.Conflict),
            (deleted, valid, _viewer, "Customer", HttpStatusCode.Conflict),
            (Guid.Empty, valid, _viewer, "Customer", HttpStatusCode.BadRequest),
            (review, new { rating = 6 }, _viewer, "Customer", HttpStatusCode.BadRequest),
            (review, new { rating = "5" }, _viewer, "Customer", HttpStatusCode.BadRequest),
            (review, new { rating = 4, comment = new string('a', 2001) }, _viewer, "Customer", HttpStatusCode.BadRequest)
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
        await AddReviewAsync(review, _viewer, Guid.NewGuid(), 2, "VISIBLE", DateTimeOffset.UtcNow);
        _moderation.ReviewIdToModerate = review;

        using HttpResponseMessage response = await UpdateAsync(review, new { rating = 5, comment = "Updated comment" },
            _viewer, "Customer");

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        JsonElement error = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("CONFLICT", error.GetProperty("code").GetString());
        Assert.Equal("The review changed before it could be updated.", error.GetProperty("message").GetString());

        await using SqliteCommand query = _database.CreateCommand();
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
        await AddReviewAsync(hiddenFirst, _viewer, product, 4, "HIDDEN", time);
        await AddReviewAsync(Guid.NewGuid(), Guid.NewGuid(), product, 2, "HIDDEN", time.AddDays(1));
        await AddReviewAsync(deleted, Guid.NewGuid(), product, 4, "DELETED", time.AddDays(2));
        await AddReviewAsync(Guid.NewGuid(), Guid.NewGuid(), product, 5, "VISIBLE", time.AddDays(3));
        await AddReviewAsync(undated, Guid.NewGuid(), product, 3, null, null);
        await AddReviewAsync(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), 4, "HIDDEN", time.AddDays(4));
        await AddReplyAsync(responseId, hiddenFirst, _staff, "Moderation reply", time);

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
        Assert.Equal(_viewer, item.GetProperty("userId").GetGuid());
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

    [Fact]
    public async Task HidingIsIdempotentAndRemovesTheReviewFromPublicResults()
    {
        Guid product = Guid.NewGuid();
        Guid review = Guid.NewGuid();
        Guid reply = Guid.NewGuid();
        DateTimeOffset createdAt = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        await AddReviewAsync(review, _viewer, product, 5, "VISIBLE", createdAt);
        await AddReviewAsync(Guid.NewGuid(), Guid.NewGuid(), product, 3, "VISIBLE", createdAt);
        await AddReplyAsync(reply, review, _staff, "Existing reply", createdAt);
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
        Assert.Equal(_viewer, managed.GetProperty("userId").GetGuid());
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
        await using AsyncServiceScope scope = _app.Services.CreateAsyncScope();
        var ratings = scope.ServiceProvider.GetRequiredService<ReviewNotificationModule.Contracts.IProductRatings>();
        var snapshot = Assert.Single(await ratings.GetRatingsAsync(CancellationToken.None));
        Assert.Equal(3d, snapshot.AverageRating);
        Assert.Equal(1, snapshot.ReviewCount);

        using var duplicate = new HttpRequestMessage(HttpMethod.Post, "/api/reviews");
        duplicate.Headers.Authorization = CreateAuthorization(_viewer, "Customer");
        duplicate.Content = JsonContent.Create(new { productId = product, rating = 5 });
        using HttpResponseMessage duplicateResponse = await _client.SendAsync(duplicate);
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
        await AddReviewAsync(visible, _viewer, product, 5, "VISIBLE", now);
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
        await AddReviewAsync(review, _viewer, product, 2, "VISIBLE", earlierUpdate);
        await ExecuteAsync($"""UPDATE "Review" SET "UpdatedAt" = {ToTestTimestamp(earlierUpdate)} WHERE "Id" = {review}""");
        _moderation.ReviewIdToModerate = review;

        using HttpResponseMessage response = await HideAsync(review, "Staff");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        JsonElement body = await response.Content.ReadFromJsonAsync<JsonElement>();
        JsonElement data = body.GetProperty("data");
        Assert.Equal("HIDDEN", data.GetProperty("status").GetString());
        Assert.Equal(earlierUpdate, data.GetProperty("updatedAt").GetDateTimeOffset());
    }

    private async Task<HttpResponseMessage> HideAsync(Guid reviewId, string? role)
    {
        using var request = new HttpRequestMessage(HttpMethod.Put, $"/api/reviews/{reviewId}/hide");
        if (role != null)
        {
            request.Headers.Authorization = CreateAuthorization(_staff, role);
        }

        return await _client.SendAsync(request);
    }

    [Fact]
    public async Task ShowingRestoresPublicResultsAndRatingsWithoutChangingContent()
    {
        Guid product = Guid.NewGuid();
        Guid review = Guid.NewGuid();
        Guid reply = Guid.NewGuid();
        DateTimeOffset createdAt = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        await AddReviewAsync(review, _viewer, product, 5, "HIDDEN", createdAt);
        await AddReviewAsync(Guid.NewGuid(), Guid.NewGuid(), product, 3, "VISIBLE", createdAt);
        await AddReplyAsync(reply, review, _staff, "Existing reply", createdAt);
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

        await using AsyncServiceScope scope = _app.Services.CreateAsyncScope();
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
        await AddReviewAsync(hidden, _viewer, product, 5, "HIDDEN", now);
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
        await AddReviewAsync(shown, _viewer, product, 2, "HIDDEN", previousUpdate);
        await AddReviewAsync(deleted, _staff, product, 3, "HIDDEN", previousUpdate);
        await ExecuteAsync($"""UPDATE "Review" SET "UpdatedAt" = {ToTestTimestamp(previousUpdate)} WHERE "Id" = {shown}""");

        _moderation.ReviewIdToModerate = shown;
        _moderation.TargetStatus = "VISIBLE";
        using HttpResponseMessage retry = await ShowAsync(shown, "Staff");
        Assert.Equal(HttpStatusCode.OK, retry.StatusCode);
        JsonElement body = await retry.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(previousUpdate, body.GetProperty("data").GetProperty("updatedAt").GetDateTimeOffset());

        _moderation.ReviewIdToModerate = deleted;
        _moderation.TargetStatus = "DELETED";
        using HttpResponseMessage conflict = await ShowAsync(deleted, "Staff");
        Assert.Equal(HttpStatusCode.Conflict, conflict.StatusCode);
        JsonElement error = await conflict.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("The review changed before it could be shown.", error.GetProperty("message").GetString());
        JsonElement managed = (await ReadManagementPageAsync(product, "?status=DELETED")).GetProperty("items")[0];
        Assert.Equal(deleted, managed.GetProperty("id").GetGuid());
        Assert.Equal(JsonValueKind.Null, managed.GetProperty("updatedAt").ValueKind);
    }

    private async Task<HttpResponseMessage> ShowAsync(Guid reviewId, string? role)
    {
        using var request = new HttpRequestMessage(HttpMethod.Put, $"/api/reviews/{reviewId}/show");
        if (role != null)
        {
            request.Headers.Authorization = CreateAuthorization(_staff, role);
        }

        return await _client.SendAsync(request);
    }

    [Fact]
    public async Task DeletingVisibleAndHiddenReviewsPreservesTheirDataAndRemovesPublicRatings()
    {
        Guid product = Guid.NewGuid();
        Guid visible = Guid.NewGuid();
        Guid hidden = Guid.NewGuid();
        Guid reply = Guid.NewGuid();
        DateTimeOffset createdAt = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        await AddReviewAsync(visible, _viewer, product, 5, "VISIBLE", createdAt);
        await AddReviewAsync(hidden, _staff, product, 2, "HIDDEN", createdAt);
        await AddReviewAsync(Guid.NewGuid(), Guid.NewGuid(), product, 3, "VISIBLE", createdAt);
        await AddReplyAsync(reply, visible, _staff, "Existing reply", createdAt);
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
        Assert.Equal(_viewer, item.GetProperty("userId").GetGuid());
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
        await using AsyncServiceScope scope = _app.Services.CreateAsyncScope();
        var ratings = scope.ServiceProvider.GetRequiredService<ReviewNotificationModule.Contracts.IProductRatings>();
        var snapshot = Assert.Single(await ratings.GetRatingsAsync(CancellationToken.None));
        Assert.Equal(1, snapshot.ReviewCount);
        Assert.Equal(3d, snapshot.AverageRating);

        using HttpResponseMessage show = await ShowAsync(visible, "Staff");
        Assert.Equal(HttpStatusCode.Conflict, show.StatusCode);
        using var duplicate = new HttpRequestMessage(HttpMethod.Post, "/api/reviews");
        duplicate.Headers.Authorization = CreateAuthorization(_viewer, "Customer");
        duplicate.Content = JsonContent.Create(new { productId = product, rating = 5 });
        using HttpResponseMessage duplicateResponse = await _client.SendAsync(duplicate);
        Assert.Equal(HttpStatusCode.Conflict, duplicateResponse.StatusCode);
    }

    [Fact]
    public async Task DeleteRejectsUnauthorizedMissingAndInvalidReviews()
    {
        Guid product = Guid.NewGuid();
        Guid visible = Guid.NewGuid();
        Guid unknown = Guid.NewGuid();
        DateTimeOffset now = DateTimeOffset.UtcNow;
        await AddReviewAsync(visible, _viewer, product, 5, "VISIBLE", now);
        await AddReviewAsync(unknown, _staff, product, 4, null, now);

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
        await AddReviewAsync(deleted, _viewer, product, 2, "VISIBLE", earlierUpdate);
        await AddReviewAsync(hidden, _staff, product, 3, "VISIBLE", earlierUpdate);
        await ExecuteAsync($"""UPDATE "Review" SET "UpdatedAt" = {ToTestTimestamp(earlierUpdate)} WHERE "Id" = {deleted}""");

        _moderation.ReviewIdToModerate = deleted;
        _moderation.TargetStatus = "DELETED";
        using HttpResponseMessage retry = await DeleteReviewAsync(deleted, "Staff");
        Assert.Equal(HttpStatusCode.OK, retry.StatusCode);
        JsonElement body = await retry.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(earlierUpdate, body.GetProperty("data").GetProperty("updatedAt").GetDateTimeOffset());

        _moderation.ReviewIdToModerate = hidden;
        _moderation.TargetStatus = "HIDDEN";
        using HttpResponseMessage conflict = await DeleteReviewAsync(hidden, "Staff");
        Assert.Equal(HttpStatusCode.Conflict, conflict.StatusCode);
        JsonElement managed = Assert.Single((await ReadManagementPageAsync(product, "?status=HIDDEN"))
            .GetProperty("items").EnumerateArray());
        Assert.Equal(hidden, managed.GetProperty("id").GetGuid());
        Assert.Equal(JsonValueKind.Null, managed.GetProperty("updatedAt").ValueKind);
    }

    private async Task<HttpResponseMessage> DeleteReviewAsync(Guid reviewId, string? role)
    {
        using var request = new HttpRequestMessage(HttpMethod.Delete, $"/api/reviews/{reviewId}");
        if (role != null)
        {
            request.Headers.Authorization = CreateAuthorization(_staff, role);
        }

        return await _client.SendAsync(request);
    }

    private async Task<JsonElement> ReadManagementPageAsync(Guid product, string query)
    {
        using HttpResponseMessage response = await GetManagementAsync(product, query, "Staff");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        JsonElement body = await response.Content.ReadFromJsonAsync<JsonElement>();
        return body.GetProperty("data");
    }

    private async Task<HttpResponseMessage> GetManagementAsync(Guid product, string query, string? role)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, $"/api/reviews/management/product/{product}{query}");
        if (role != null)
        {
            request.Headers.Authorization = CreateAuthorization(_staff, role);
        }

        return await _client.SendAsync(request);
    }

    private async Task<HttpResponseMessage> UpdateAsync(Guid reviewId, object body, Guid? viewerId, string role)
    {
        using var request = new HttpRequestMessage(HttpMethod.Put, $"/api/reviews/{reviewId}");
        request.Content = JsonContent.Create(body);
        if (viewerId.HasValue)
        {
            request.Headers.Authorization = CreateAuthorization(viewerId.Value, role);
        }

        return await _client.SendAsync(request);
    }

    private AuthenticationHeaderValue CreateAuthorization(Guid viewerId, string role)
    {
        var token = new SecurityTokenDescriptor
        {
            Issuer = TokenAudience,
            Audience = TokenAudience,
            Expires = DateTime.UtcNow.AddMinutes(5),
            Claims = new Dictionary<string, object> { ["sub"] = viewerId.ToString(), ["role"] = role },
            SigningCredentials = new SigningCredentials(_signingKey, SecurityAlgorithms.HmacSha256)
        };
        return new AuthenticationHeaderValue("Bearer", new JsonWebTokenHandler().CreateToken(token));
    }

    public async Task DisposeAsync()
    {
        _client?.Dispose();
        if (_app != null)
        {
            await _app.DisposeAsync();
        }
        await _database.DisposeAsync();
    }

    private async Task<JsonElement> GetPageAsync(Guid product, string query = "", Guid? viewerId = null)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, $"/api/reviews/product/{product}{query}");
        if (viewerId.HasValue)
        {
            request.Headers.Authorization = CreateAuthorization(viewerId.Value, "Customer");
        }
        using HttpResponseMessage response = await _client.SendAsync(request);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        JsonElement body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(body.GetProperty("success").GetBoolean());
        return body.GetProperty("data");
    }

    private static List<Guid> ReadIds(JsonElement page) =>
        page.GetProperty("items").EnumerateArray().Select(item => item.GetProperty("id").GetGuid()).ToList();

    private Task AddReviewAsync(Guid id, Guid author, Guid product, int rating, string? status, DateTimeOffset? createdAt) =>
        ExecuteAsync($"""
            INSERT INTO "Review" ("Id", "UserId", "ProductId", "Rating", "Comment", "Status", "CreatedAt")
            VALUES ({id}, {author}, {product}, {rating}, 'Review comment', {status}, {ToTestTimestamp(createdAt)})
            """);

    private Task AddReplyAsync(Guid id, Guid review, Guid author, string content, DateTimeOffset createdAt) =>
        ExecuteAsync($"""
            INSERT INTO "ReviewResponse" ("Id", "ReviewId", "UserId", "Content", "CreatedAt")
            VALUES ({id}, {review}, {author}, {content}, {ToTestTimestamp(createdAt)})
            """);

    private async Task ExecuteAsync(FormattableString sql)
    {
        await using AsyncServiceScope scope = _app.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<ReviewNotificationDbContext>().Database.ExecuteSqlInterpolatedAsync(sql);
    }

    private static long? ToTestTimestamp(DateTimeOffset? timestamp)
    {
        DateTimeOffsetToBinaryConverter converter = new DateTimeOffsetToBinaryConverter();
        return (long?)converter.ConvertToProvider(timestamp);
    }

    private sealed class ReviewModerationInterceptor : DbCommandInterceptor
    {
        internal Guid? ReviewIdToModerate { get; set; }
        internal string TargetStatus { get; set; } = "HIDDEN";

        public override async ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(DbCommand command,
            CommandEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            if (!ReviewIdToModerate.HasValue || eventData.CommandSource != CommandSource.ExecuteUpdate)
            {
                return result;
            }

            using SqliteCommand moderation = ((SqliteConnection)command.Connection!).CreateCommand();
            moderation.CommandText = """UPDATE "Review" SET "Status" = $status WHERE "Id" = $id""";
            moderation.Parameters.AddWithValue("$id", ReviewIdToModerate.Value);
            moderation.Parameters.AddWithValue("$status", TargetStatus);
            ReviewIdToModerate = null;
            await moderation.ExecuteNonQueryAsync(cancellationToken);
            return result;
        }
    }

    private sealed class ReviewTestModelCustomizer : ModelCustomizer
    {
        public ReviewTestModelCustomizer(ModelCustomizerDependencies dependencies) : base(dependencies)
        {
        }

        public override void Customize(ModelBuilder builder, DbContext context)
        {
            base.Customize(builder, context);
            foreach (var property in builder.Model.GetEntityTypes().SelectMany(entity => entity.GetProperties())
                .Where(property => property.ClrType == typeof(DateTimeOffset?)))
            {
                property.SetValueConverter(new DateTimeOffsetToBinaryConverter());
            }
        }
    }
}
