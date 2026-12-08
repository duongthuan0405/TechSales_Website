using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using AuthModule.Infrastructure.Persistence;
using CommonModule.Presentation.Middlewares;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Npgsql;
using ReviewNotificationModule.Infrastructure.Persistence;
using TechSalesBE.WebAPI.Integration;
using Xunit;
using AuthRegistration = AuthModule.Presentation.ModuleRegistration.ModuleRegistration;
using CommonRegistration = CommonModule.Presentation.ModuleRegistration.ModuleRegistration;
using ReviewRegistration = ReviewNotificationModule.Presentation.ModuleRegistration.ModuleRegistration;

namespace ReviewNotificationModule.Tests;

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
        builder.Services.AddScoped<ReviewNotificationModule.Application.Ports.IReviewOrders, MockReviewOrdersAdapter>();
        builder.Services.AddScoped<ReviewNotificationModule.Application.Ports.IReviewUsers, MockReviewUsersAdapter>();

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
        RETURNING "Id"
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

    internal Task WaitForTwoInsertsAsync() => WaitForBlockedQueryAsync("""INSERT INTO review_notification."Review" """, 2);

    internal async Task WaitForBlockedQueryAsync(string queryFragment, int minimumWaiting = 1)
    {
        await using NpgsqlConnection db = await OpenAsync();
        await using var command = new NpgsqlCommand("""
            SELECT COUNT(*) FROM pg_stat_activity
            WHERE datname = current_database() AND application_name = $1
                AND wait_event_type = 'Lock' AND strpos(query, $2) > 0
            """, db);
        command.Parameters.Add(new NpgsqlParameter { Value = ApplicationName });
        command.Parameters.Add(new NpgsqlParameter { Value = queryFragment });
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        while ((long)(await command.ExecuteScalarAsync(timeout.Token))! < minimumWaiting)
        {
            await Task.Delay(20, timeout.Token);
        }
    }

    internal async Task<ReviewHttpResult> CreateReviewAsync(string? token, object body)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/reviews");
        request.Content = body as HttpContent ?? JsonContent.Create(body);
        return await SendAsync(request, token);
    }

    internal async Task<ReviewHttpResult> CreateReviewResponseAsync(Guid reviewId, string token)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, $"/api/reviews/{reviewId}/responses");
        request.Content = JsonContent.Create(new { content = "Thank you." });
        return await SendAsync(request, token);
    }

    internal async Task<ReviewHttpResult> DeleteReviewAsync(Guid reviewId, string token)
    {
        using var request = new HttpRequestMessage(HttpMethod.Delete, $"/api/reviews/{reviewId}");
        return await SendAsync(request, token);
    }

    private async Task<ReviewHttpResult> SendAsync(HttpRequestMessage request, string? token)
    {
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
