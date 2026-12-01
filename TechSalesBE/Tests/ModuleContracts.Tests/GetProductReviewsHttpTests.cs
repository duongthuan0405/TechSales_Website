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
            options.UseSqlite(_database).ReplaceService<IModelCustomizer, ReviewTestModelCustomizer>());
        builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(options =>
        {
            options.MapInboundClaims = false;
            options.TokenValidationParameters = new TokenValidationParameters
            {
                ValidIssuer = TokenAudience,
                ValidAudience = TokenAudience,
                IssuerSigningKey = _signingKey,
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
            var token = new SecurityTokenDescriptor
            {
                Issuer = TokenAudience,
                Audience = TokenAudience,
                Expires = DateTime.UtcNow.AddMinutes(5),
                Claims = new Dictionary<string, object> { ["sub"] = viewerId.Value.ToString() },
                SigningCredentials = new SigningCredentials(_signingKey, SecurityAlgorithms.HmacSha256)
            };
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", new JsonWebTokenHandler().CreateToken(token));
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
