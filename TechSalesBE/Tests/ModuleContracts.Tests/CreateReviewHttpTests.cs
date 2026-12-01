using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using AuthModule.Infrastructure.Persistence;
using CommonModule.Presentation.Middlewares;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Npgsql;
using ReviewNotificationModule.Contracts;
using ReviewNotificationModule.Infrastructure.Persistence;
using TechSalesBE.WebAPI.Integration;
using Xunit;
using AuthRegistration = AuthModule.Presentation.ModuleRegistration.ModuleRegistration;
using CommonRegistration = CommonModule.Presentation.ModuleRegistration.ModuleRegistration;
using ReviewRegistration = ReviewNotificationModule.Presentation.ModuleRegistration.ModuleRegistration;

namespace ModuleContracts.Tests;

public sealed class CreateReviewHttpTests : IClassFixture<CreateReviewTestApp>
{
    private readonly CreateReviewTestApp _app;

    public CreateReviewHttpTests(CreateReviewTestApp app)
    {
        _app = app;
    }

    [ReviewPostgresFact(DisplayName = "REV-CREATE-01 Creates a visible review and uses only trusted identity and timestamps")]
    public async Task CreatesReviewAndRefreshesRatings()
    {
        Guid product = CreateReviewTestApp.Product(1);
        ReviewHttpResult result = await _app.CreateReviewAsync(_app.Customer.Token, new
        {
            productId = product, rating = 5, comment = "Works well",
            userId = _app.OtherCustomer.Id, status = "DELETED", createdAt = "2000-01-01", updatedAt = "2000-01-02"
        });

        Assert.Equal(201, result.StatusCode);
        Assert.Equal("Review created successfully.", result.Body.GetProperty("message").GetString());
        Assert.True(result.Body.GetProperty("success").GetBoolean());
        JsonElement data = result.Body.GetProperty("data");
        Assert.NotEqual(Guid.Empty, data.GetProperty("id").GetGuid());
        Assert.Equal(_app.Customer.Id, data.GetProperty("userId").GetGuid());
        Assert.Equal(product, data.GetProperty("productId").GetGuid());
        Assert.Equal(5, data.GetProperty("rating").GetInt32());
        Assert.Equal("Works well", data.GetProperty("comment").GetString());
        Assert.Equal("VISIBLE", data.GetProperty("status").GetString());
        Assert.InRange(data.GetProperty("createdAt").GetDateTimeOffset(), DateTimeOffset.UtcNow.AddMinutes(-1), DateTimeOffset.UtcNow);
        Assert.Equal(JsonValueKind.Null, data.GetProperty("updatedAt").ValueKind);
        Assert.Equal(data.GetProperty("id").GetGuid(), (Guid)(await _app.ScalarAsync(
            """SELECT "Id" FROM review_notification."Review" WHERE "UserId" = $1 AND "ProductId" = $2 AND "Status" = 'VISIBLE'""",
            _app.Customer.Id, product))!);

        await using AsyncServiceScope scope = _app.CreateScope();
        IProductRatings ratings = scope.ServiceProvider.GetRequiredService<IProductRatings>();
        ProductRatingSnapshot rating = Assert.Single(await ratings.GetRatingsAsync(default), row => row.ProductId == product);
        Assert.Equal(5d, rating.AverageRating);
        Assert.Equal(1, rating.ReviewCount);
    }

    [ReviewPostgresFact(DisplayName = "REV-CREATE-02 Accepts optional comments and Unicode length boundaries")]
    public async Task AcceptsBoundaryValues()
    {
        Guid product = CreateReviewTestApp.Product(2);
        ReviewHttpResult omitted = await _app.CreateReviewAsync(_app.Customer.Token, new { productId = product, rating = 1 });
        Assert.Equal(201, omitted.StatusCode);
        Assert.Equal(JsonValueKind.Null, omitted.Body.GetProperty("data").GetProperty("comment").ValueKind);

        Guid otherProduct = CreateReviewTestApp.Product(3);
        string comment = string.Concat(Enumerable.Repeat(char.ConvertFromUtf32(0x1F600), 2000));
        ReviewHttpResult boundary = await _app.CreateReviewAsync(_app.Customer.Token, new { productId = otherProduct, rating = 5, comment });
        Assert.Equal(201, boundary.StatusCode);
        Assert.Equal(comment, boundary.Body.GetProperty("data").GetProperty("comment").GetString());
    }

    [ReviewPostgresFact(DisplayName = "REV-CREATE-03 Rejects invalid IDs, ratings, comments and JSON types")]
    public async Task RejectsInvalidRequestsWithoutSaving()
    {
        Guid product = CreateReviewTestApp.Product(4);
        foreach ((object body, string field) in new (object, string)[]
        {
            (new { rating = 3 }, "ProductId"),
            (new { productId = Guid.Empty, rating = 3 }, "ProductId"),
            (new { productId = product }, "Rating"),
            (new { productId = product, rating = 0 }, "Rating"),
            (new { productId = product, rating = 6 }, "Rating"),
            (new { productId = product, rating = 3, comment = new string('a', 2001) }, "Comment"),
            (new { productId = product, rating = 3, comment = "a\0b" }, "Comment")
        })
        {
            ReviewHttpResult invalid = await _app.CreateReviewAsync(_app.Customer.Token, body);
            AssertError(invalid, 400, "BAD_REQUEST");
            Assert.Equal(1, invalid.Body.GetProperty("data").GetProperty(field).GetArrayLength());
        }

        foreach (object body in new object[]
        {
            new { productId = "not-a-guid", rating = 3 },
            new { productId = product, rating = 1.5 },
            new { productId = product, rating = "5" },
            new { productId = product, rating = (int?)null },
            new { productId = product, rating = 2147483648L },
            new StringContent("{", Encoding.UTF8, "application/json")
        })
        {
            AssertError(await _app.CreateReviewAsync(_app.Customer.Token, body), 400, "BAD_REQUEST");
        }

        using StringContent unsupported = new StringContent("plain", Encoding.UTF8, "text/plain");
        Assert.Equal(415, (await _app.CreateReviewAsync(_app.Customer.Token, unsupported)).StatusCode);
        Assert.Equal(0L, await _app.CountReviewsAsync(product));
        Assert.Equal(0L, await _app.CountReviewsAsync(Guid.Empty));
    }

    [ReviewPostgresFact(DisplayName = "REV-CREATE-04 Requires a current Customer role and a valid JWT")]
    public async Task ChecksAuthenticationAndRoles()
    {
        Guid product = CreateReviewTestApp.Product(5);
        var body = new { productId = product, rating = 3 };
        AssertError(await _app.CreateReviewAsync(null, body), 401, "UNAUTHORIZED");
        AssertError(await _app.CreateReviewAsync("invalid-token", body), 401, "UNAUTHORIZED");
        ReviewTestActor inactive = await _app.CreateActorAsync(Guid.NewGuid(), "Customer");
        await _app.ScalarAsync("""UPDATE identify_access."User" SET "Status" = 'INACTIVE' WHERE "Id" = $1""", inactive.Id);
        AssertError(await _app.CreateReviewAsync(inactive.Token, body), 401, "UNAUTHORIZED");
        foreach (string role in new[] { "Staff", "Business Admin", "Technical Admin" })
        {
            ReviewTestActor actor = await _app.CreateActorAsync(Guid.NewGuid(), role);
            AssertError(await _app.CreateReviewAsync(actor.Token, body), 403, "FORBIDDEN");
        }
        Assert.Equal(0L, await _app.CountReviewsAsync(product));
    }

    [ReviewPostgresFact(DisplayName = "REV-CREATE-05 Rejects an unlisted delivery or a delivery owned by another customer")]
    public async Task RequiresTheCustomersOwnDelivery()
    {
        Guid deliveredToCustomer = CreateReviewTestApp.Product(6);
        Guid unlisted = CreateReviewTestApp.Product(99);
        AssertError(await _app.CreateReviewAsync(_app.Customer.Token, new { productId = unlisted, rating = 4 }), 403, "FORBIDDEN");
        AssertError(await _app.CreateReviewAsync(_app.OtherCustomer.Token,
            new { productId = deliveredToCustomer, rating = 4, userId = _app.Customer.Id }), 403, "FORBIDDEN");
        Assert.Equal(0L, await _app.CountReviewsAsync(unlisted));
        Assert.Equal(0L, await _app.CountReviewsAsync(deliveredToCustomer));
    }

    [ReviewPostgresFact(DisplayName = "REV-CREATE-06 All existing review statuses block another review by the same customer")]
    public async Task RejectsDuplicateReviewsRegardlessOfStatus()
    {
        int productNumber = 7;
        foreach (string? status in new string?[] { "VISIBLE", "HIDDEN", "DELETED", null })
        {
            Guid product = CreateReviewTestApp.Product(productNumber++);
            await _app.SeedReviewAsync(_app.Customer.Id, product, status);
            ReviewHttpResult duplicate = await _app.CreateReviewAsync(_app.Customer.Token, new { productId = product, rating = 5 });
            AssertError(duplicate, 409, "CONFLICT");
            AssertDuplicateMessage(duplicate);
            Assert.Equal(1L, await _app.CountReviewsAsync(product));
        }
    }

    [ReviewPostgresFact(DisplayName = "REV-CREATE-07 PostgreSQL rejects one of two competing inserts")]
    public async Task ConcurrentRequestsCreateExactlyOneReview()
    {
        Guid product = CreateReviewTestApp.Product(11);
        var body = new { productId = product, rating = 4 };
        await using NpgsqlConnection blocker = await _app.OpenAsync();
        await using NpgsqlTransaction transaction = await blocker.BeginTransactionAsync();
        await using var command = new NpgsqlCommand("""LOCK TABLE review_notification."Review" IN SHARE MODE""", blocker, transaction);
        await command.ExecuteNonQueryAsync();

        Task<ReviewHttpResult> first = _app.CreateReviewAsync(_app.Customer.Token, body);
        Task<ReviewHttpResult> second = _app.CreateReviewAsync(_app.Customer.Token, body);
        await _app.WaitForTwoInsertsAsync();
        await transaction.CommitAsync();

        ReviewHttpResult[] results = await Task.WhenAll(first, second);
        Assert.Single(results, result => result.StatusCode == 201);
        ReviewHttpResult duplicate = Assert.Single(results, result => result.StatusCode == 409);
        AssertError(duplicate, 409, "CONFLICT");
        AssertDuplicateMessage(duplicate);
        Assert.Equal(1L, await _app.CountReviewsAsync(product));
    }

    [ReviewPostgresFact(DisplayName = "REV-CREATE-08 Two eligible customers can review the same product")]
    public async Task UniquenessIsScopedToTheCustomer()
    {
        Guid product = CreateReviewTestApp.Product(12);
        Assert.Equal(201, (await _app.CreateReviewAsync(_app.Customer.Token, new { productId = product, rating = 4 })).StatusCode);
        Assert.Equal(201, (await _app.CreateReviewAsync(_app.OtherCustomer.Token, new { productId = product, rating = 2 })).StatusCode);
        Assert.Equal(2L, await _app.CountReviewsAsync(product));
    }

    [ReviewPostgresFact(DisplayName = "REV-CREATE-09 Migration stops on legacy duplicates and preserves both rows")]
    public async Task MigrationRejectsExistingDuplicatesWithoutDeletingData()
    {
        Guid product = CreateReviewTestApp.Product(101);
        await using AsyncServiceScope scope = _app.CreateScope();
        ReviewNotificationDbContext db = scope.ServiceProvider.GetRequiredService<ReviewNotificationDbContext>();
        IMigrator migrator = db.GetService<IMigrator>();
        await migrator.MigrateAsync("20261116143310_CREATE_Db");
        try
        {
            await _app.SeedReviewAsync(_app.Customer.Id, product, "HIDDEN");
            await _app.SeedReviewAsync(_app.Customer.Id, product, "DELETED");
            PostgresException error = await Assert.ThrowsAsync<PostgresException>(() => migrator.MigrateAsync());
            Assert.Contains("Duplicate review user/product pairs exist.", error.MessageText);
            Assert.Equal(2L, await _app.CountReviewsAsync(product));
        }
        finally
        {
            await _app.ScalarAsync("""DELETE FROM review_notification."Review" WHERE "ProductId" = $1""", product);
            await migrator.MigrateAsync();
        }
    }

    private static void AssertError(ReviewHttpResult result, int status, string code)
    {
        Assert.Equal(status, result.StatusCode);
        Assert.False(result.Body.GetProperty("success").GetBoolean());
        Assert.Equal(code, result.Body.GetProperty("code").GetString());
    }

    private static void AssertDuplicateMessage(ReviewHttpResult result)
    {
        Assert.Equal("You have already reviewed this product.", result.Body.GetProperty("message").GetString());
    }
}

public sealed class ReviewPostgresFactAttribute : FactAttribute
{
    internal const string ConnectionVariable = "REVIEW_TEST_POSTGRES";

    public ReviewPostgresFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(ConnectionVariable)))
        {
            Skip = $"Set {ConnectionVariable} to a dedicated PostgreSQL test instance.";
        }
    }
}

public sealed class CreateReviewTestApp : IAsyncLifetime
{
    private const string ApplicationName = "create_review_tests";
    private const string TokenIssuer = "ReviewTests";
    private readonly string _databaseName = "review_test_" + Guid.NewGuid().ToString("N");
    private readonly byte[] _signingKey = RandomNumberGenerator.GetBytes(32);
    private WebApplication? _app;
    private HttpClient? _client;
    private string _adminConnection = null!;
    private string _connection = null!;
    private bool _databaseCreated;

    internal ReviewTestActor Customer { get; private set; } = null!;
    internal ReviewTestActor OtherCustomer { get; private set; } = null!;

    public async Task InitializeAsync()
    {
        string? configured = Environment.GetEnvironmentVariable(ReviewPostgresFactAttribute.ConnectionVariable);
        if (string.IsNullOrWhiteSpace(configured))
        {
            return;
        }

        var connection = new NpgsqlConnectionStringBuilder(configured) { Pooling = false, ApplicationName = ApplicationName };
        _adminConnection = connection.ConnectionString;
        connection.Database = _databaseName;
        _connection = connection.ConnectionString;
        try
        {
            await using (var admin = NpgsqlDataSource.Create(_adminConnection))
            await using (NpgsqlCommand create = admin.CreateCommand($"""CREATE DATABASE "{_databaseName}" """))
            {
                await create.ExecuteNonQueryAsync();
                _databaseCreated = true;
            }

            Guid customerId = Guid.NewGuid();
            Guid otherCustomerId = Guid.NewGuid();
            Dictionary<string, string?> settings = new Dictionary<string, string?>
            {
                ["AUTH:DbConnectionString"] = _connection,
                ["AUTH:JWT:SecretKey"] = Convert.ToBase64String(_signingKey),
                ["AUTH:JWT:Issuer"] = TokenIssuer,
                ["AUTH:JWT:Audience"] = TokenIssuer,
                ["REVIEWNOTIFICATION:DbConnectionString"] = _connection,
                [$"ReviewOrdersMock:DeliveredProducts:{otherCustomerId:D}:0"] = Product(12).ToString()
            };
            for (int number = 1; number <= 12; number++)
            {
                settings.Add($"ReviewOrdersMock:DeliveredProducts:{customerId:D}:{number - 1}", Product(number).ToString());
            }

            var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = Environments.Development });
            builder.Logging.ClearProviders();
            builder.Configuration.Sources.Clear();
            builder.Configuration.AddInMemoryCollection(settings);
            builder.Host.UseDefaultServiceProvider(options => options.ValidateOnBuild = false);
            builder.WebHost.UseUrls("http://127.0.0.1:0");
            CommonRegistration.RegisterModule(builder.Services, builder.Configuration);
            AuthRegistration.RegisterModule(builder.Services, builder.Configuration);
            ReviewRegistration.RegisterModule(builder.Services, builder.Configuration);
            IntegrationRegistration.RegisterModule(builder.Services);

            _app = builder.Build();
            await using (AsyncServiceScope scope = CreateScope())
            {
                await scope.ServiceProvider.GetRequiredService<AuthDbContext>().Database.EnsureCreatedAsync();
                await scope.ServiceProvider.GetRequiredService<ReviewNotificationDbContext>().Database.MigrateAsync();
            }
            _app.UseMiddleware<GlobalExceptionMiddleware>();
            _app.UseRouting();
            _app.UseAuthentication();
            _app.UseRateLimiter();
            _app.UseAuthorization();
            _app.MapControllers();
            await _app.StartAsync();
            _client = new HttpClient(new HttpClientHandler { UseProxy = false })
            {
                BaseAddress = new Uri(_app.Urls.Single()),
                Timeout = TimeSpan.FromSeconds(30)
            };

            Customer = await CreateActorAsync(customerId, "Customer");
            OtherCustomer = await CreateActorAsync(otherCustomerId, "Customer");
        }
        catch
        {
            await DisposeAsync();
            throw;
        }
    }

    public async Task DisposeAsync()
    {
        _client?.Dispose();
        try
        {
            if (_app != null)
            {
                await _app.DisposeAsync();
                _app = null;
            }
        }
        finally
        {
            if (_databaseCreated)
            {
                await using var admin = NpgsqlDataSource.Create(_adminConnection);
                await using NpgsqlCommand drop = admin.CreateCommand($"""DROP DATABASE "{_databaseName}" """);
                await drop.ExecuteNonQueryAsync();
                _databaseCreated = false;
            }
        }
    }

    internal AsyncServiceScope CreateScope() => _app!.Services.CreateAsyncScope();

    internal static Guid Product(int number) => new Guid(number, 0, 0, new byte[8]);

    internal async Task<ReviewTestActor> CreateActorAsync(Guid id, string role)
    {
        string email = $"{id:N}@example.test";
        await ScalarAsync("""
            INSERT INTO identify_access."User" ("Id", "Email", "HashedPassword", "Status")
            VALUES ($1, $2, 'fixture-password-not-used', 'ACTIVE')
            """, id, email);
        await ScalarAsync("""
            INSERT INTO identify_access."UserRole" ("UserId", "RoleId")
            SELECT $1, "Id" FROM identify_access."Role" WHERE "Name" = $2
            """, id, role);

        var descriptor = new SecurityTokenDescriptor
        {
            Issuer = TokenIssuer,
            Audience = TokenIssuer,
            Expires = DateTime.UtcNow.AddMinutes(10),
            Claims = new Dictionary<string, object> { ["sub"] = id.ToString(), ["role"] = "Customer" },
            SigningCredentials = new SigningCredentials(new SymmetricSecurityKey(_signingKey), SecurityAlgorithms.HmacSha256)
        };
        return new ReviewTestActor(id, new JsonWebTokenHandler().CreateToken(descriptor));
    }

    internal async Task<NpgsqlConnection> OpenAsync()
    {
        var connection = new NpgsqlConnection(_connection);
        try
        {
            await connection.OpenAsync();
            return connection;
        }
        catch
        {
            await connection.DisposeAsync();
            throw;
        }
    }

    internal async Task<long> CountReviewsAsync(Guid product) => (long)(await ScalarAsync(
        """SELECT COUNT(*) FROM review_notification."Review" WHERE "ProductId" = $1""", product))!;

    internal Task<object?> SeedReviewAsync(Guid user, Guid product, string? status) => ScalarAsync("""
        INSERT INTO review_notification."Review" ("Id", "UserId", "ProductId", "Rating", "Status")
        VALUES ($1, $2, $3, 2, NULLIF($4, ''))
        """, Guid.NewGuid(), user, product, status ?? string.Empty);

    internal async Task<object?> ScalarAsync(string sql, params object[] parameters)
    {
        await using NpgsqlConnection db = await OpenAsync();
        await using var command = new NpgsqlCommand(sql, db);
        foreach (object parameter in parameters)
        {
            command.Parameters.Add(new NpgsqlParameter { Value = parameter });
        }
        return await command.ExecuteScalarAsync();
    }

    internal async Task WaitForTwoInsertsAsync()
    {
        await using NpgsqlConnection db = await OpenAsync();
        await using var command = new NpgsqlCommand("""
            SELECT COUNT(*) FROM pg_stat_activity
            WHERE datname = current_database() AND application_name = $1
                AND wait_event_type = 'Lock' AND query LIKE 'INSERT INTO review_notification.%'
            """, db);
        command.Parameters.Add(new NpgsqlParameter { Value = ApplicationName });
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        while ((long)(await command.ExecuteScalarAsync(timeout.Token))! < 2)
        {
            await Task.Delay(20, timeout.Token);
        }
    }

    internal async Task<ReviewHttpResult> CreateReviewAsync(string? token, object body)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/reviews");
        request.Content = body as HttpContent ?? JsonContent.Create(body);
        if (token != null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }
        using HttpResponseMessage response = await _client!.SendAsync(request);
        JsonElement json = await response.Content.ReadFromJsonAsync<JsonElement>();
        return new ReviewHttpResult((int)response.StatusCode, json);
    }
}

internal sealed record ReviewTestActor(Guid Id, string Token);

internal sealed record ReviewHttpResult(int StatusCode, JsonElement Body);
