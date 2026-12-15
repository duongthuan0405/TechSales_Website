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

namespace ReviewNotificationModule.Tests;

public abstract class ReviewHttpTestBase : IAsyncLifetime
{
    private const string TokenAudience = "ProductReviewsTests";
    protected readonly SqliteConnection Database = new SqliteConnection("Data Source=:memory:");
    protected readonly ReviewModerationInterceptor Moderation = new ReviewModerationInterceptor();
    private readonly SymmetricSecurityKey _signingKey = new SymmetricSecurityKey(RandomNumberGenerator.GetBytes(32));
    protected readonly Guid Viewer = Guid.NewGuid();
    protected readonly Guid Staff = Guid.NewGuid();
    protected WebApplication App = null!;
    protected HttpClient Client = null!;

    public async Task InitializeAsync()
    {
        await Database.OpenAsync();
        WebApplicationBuilder builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            EnvironmentName = Environments.Development
        });
        builder.WebHost.UseTestServer();
        builder.Logging.ClearProviders();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["REVIEWNOTIFICATION:DbConnectionString"] = "Host=unused;Database=unused",
            [$"ReviewUsersMock:Profiles:{Viewer:D}:FullName"] = "Test Customer",
            [$"ReviewUsersMock:Profiles:{Viewer:D}:AvatarUrl"] = "https://example.test/customer.png",
            [$"ReviewUsersMock:Profiles:{Viewer:D}:Email"] = "private@example.test",
            [$"ReviewUsersMock:Profiles:{Viewer:D}:Phone"] = "123456789",
            [$"ReviewUsersMock:Profiles:{Staff:D}:FullName"] = "Test Staff Member",
            [$"ReviewUsersMock:Profiles:{Staff:D}:AvatarUrl"] = "https://example.test/staff.png"
        });
        CommonRegistration.RegisterModule(builder.Services, builder.Configuration);
        ReviewRegistration.RegisterModule(builder.Services, builder.Configuration);
        IntegrationRegistration.RegisterModule(builder.Services);
        builder.Services.AddScoped<ReviewNotificationModule.Application.Ports.IReviewOrders, MockReviewOrdersAdapter>();
        builder.Services.AddScoped<ReviewNotificationModule.Application.Ports.IReviewUsers, MockReviewUsersAdapter>();
        builder.Services.RemoveAll<IDbContextOptionsConfiguration<ReviewNotificationDbContext>>();
        builder.Services.AddDbContext<ReviewNotificationDbContext>(options =>
            options.UseSqlite(Database).ReplaceService<IModelCustomizer, ReviewTestModelCustomizer>()
                .AddInterceptors(Moderation));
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
        App = builder.Build();
        await using (AsyncServiceScope scope = App.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<ReviewNotificationDbContext>().Database.EnsureCreatedAsync();
        }
        App.UseMiddleware<GlobalExceptionMiddleware>();
        App.UseAuthentication();
        App.UseAuthorization();
        App.MapControllers();
        await App.StartAsync();
        Client = App.GetTestClient();
    }

    protected async Task<HttpResponseMessage> HideAsync(Guid reviewId, string? role)
    {
        using var request = new HttpRequestMessage(HttpMethod.Put, $"/api/reviews/{reviewId}/hide");
        if (role != null)
        {
            request.Headers.Authorization = CreateAuthorization(Staff, role);
        }

        return await Client.SendAsync(request);
    }

    protected async Task<HttpResponseMessage> ShowAsync(Guid reviewId, string? role)
    {
        using var request = new HttpRequestMessage(HttpMethod.Put, $"/api/reviews/{reviewId}/show");
        if (role != null)
        {
            request.Headers.Authorization = CreateAuthorization(Staff, role);
        }

        return await Client.SendAsync(request);
    }

    protected async Task<HttpResponseMessage> DeleteReviewAsync(Guid reviewId, string? role)
    {
        using var request = new HttpRequestMessage(HttpMethod.Delete, $"/api/reviews/{reviewId}");
        if (role != null)
        {
            request.Headers.Authorization = CreateAuthorization(Staff, role);
        }

        return await Client.SendAsync(request);
    }

    protected async Task<JsonElement> ReadManagementPageAsync(Guid product, string query)
    {
        using HttpResponseMessage response = await GetManagementAsync(product, query, "Staff");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        JsonElement body = await response.Content.ReadFromJsonAsync<JsonElement>();
        return body.GetProperty("data");
    }

    protected async Task<HttpResponseMessage> GetManagementAsync(Guid product, string query, string? role)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, $"/api/reviews/management/product/{product}{query}");
        if (role != null)
        {
            request.Headers.Authorization = CreateAuthorization(Staff, role);
        }

        return await Client.SendAsync(request);
    }

    protected async Task<HttpResponseMessage> UpdateAsync(Guid reviewId, object body, Guid? viewerId, string role)
    {
        using var request = new HttpRequestMessage(HttpMethod.Put, $"/api/reviews/{reviewId}");
        request.Content = JsonContent.Create(body);
        if (viewerId.HasValue)
        {
            request.Headers.Authorization = CreateAuthorization(viewerId.Value, role);
        }

        return await Client.SendAsync(request);
    }

    protected AuthenticationHeaderValue CreateAuthorization(Guid viewerId, string role)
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
        Client?.Dispose();
        if (App != null)
        {
            await App.DisposeAsync();
        }
        await Database.DisposeAsync();
    }

    protected async Task<JsonElement> GetPageAsync(Guid product, string query = "", Guid? viewerId = null)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, $"/api/reviews/product/{product}{query}");
        if (viewerId.HasValue)
        {
            request.Headers.Authorization = CreateAuthorization(viewerId.Value, "Customer");
        }
        using HttpResponseMessage response = await Client.SendAsync(request);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        JsonElement body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(body.GetProperty("success").GetBoolean());
        return body.GetProperty("data");
    }

    protected static List<Guid> ReadIds(JsonElement page) =>
        page.GetProperty("items").EnumerateArray().Select(item => item.GetProperty("id").GetGuid()).ToList();

    protected Task AddReviewAsync(Guid id, Guid author, Guid product, int rating, string? status, DateTimeOffset? createdAt) =>
        ExecuteAsync($"""
            INSERT INTO "Review" ("Id", "UserId", "ProductId", "Rating", "Comment", "Status", "CreatedAt")
            VALUES ({id}, {author}, {product}, {rating}, 'Review comment', {status}, {ToTestTimestamp(createdAt)})
            """);

    protected Task AddReplyAsync(Guid id, Guid review, Guid author, string content, DateTimeOffset createdAt) =>
        ExecuteAsync($"""
            INSERT INTO "ReviewResponse" ("Id", "ReviewId", "UserId", "Content", "CreatedAt")
            VALUES ({id}, {review}, {author}, {content}, {ToTestTimestamp(createdAt)})
            """);

    protected async Task ExecuteAsync(FormattableString sql)
    {
        await using AsyncServiceScope scope = App.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<ReviewNotificationDbContext>().Database.ExecuteSqlInterpolatedAsync(sql);
    }

    protected static long? ToTestTimestamp(DateTimeOffset? timestamp)
    {
        DateTimeOffsetToBinaryConverter converter = new DateTimeOffsetToBinaryConverter();
        return (long?)converter.ConvertToProvider(timestamp);
    }

    protected sealed class ReviewModerationInterceptor : DbCommandInterceptor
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
