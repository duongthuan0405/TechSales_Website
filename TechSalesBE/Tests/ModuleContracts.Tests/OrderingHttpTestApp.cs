using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Encodings.Web;
using CommonModule.Presentation.Middlewares;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using OrderingModule.Infrastructure.Persistence;
using TechSalesBE.WebAPI.Integration;
using CommonRegistration = CommonModule.Presentation.ModuleRegistration.ModuleRegistration;
using OrderingRegistration = OrderingModule.Presentation.ModuleRegistration.ModuleRegistration;

namespace ModuleContracts.Tests;

internal sealed class OrderingHttpTestApp : IAsyncDisposable
{
    private readonly WebApplication _app;
    private readonly SqliteConnection _connection;
    private readonly HttpClient _client;

    public OrderingCheckoutMockData Mocks { get; }
    public OrderingSaveFailureInterceptor SaveFailure { get; }

    private OrderingHttpTestApp(WebApplication app, SqliteConnection connection,
        OrderingSaveFailureInterceptor saveFailure)
    {
        _app = app;
        _connection = connection;
        _client = app.GetTestClient();
        Mocks = app.Services.GetRequiredService<OrderingCheckoutMockData>();
        SaveFailure = saveFailure;
    }

    public static async Task<OrderingHttpTestApp> CreateAsync(Action<IServiceCollection>? configure = null)
    {
        SqliteConnection connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        WebApplicationBuilder builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            EnvironmentName = "Testing"
        });
        builder.WebHost.UseTestServer();
        builder.Logging.ClearProviders();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ORDERING:DbConnectionString"] = "Host=unused;Database=unused"
        });
        CommonRegistration.RegisterModule(builder.Services, builder.Configuration);
        OrderingRegistration.RegisterModule(builder.Services, builder.Configuration);
        IntegrationRegistration.RegisterModule(builder.Services, builder.Environment);
        OrderingFixtureRegistration.Register(builder.Services);
        builder.Services.RemoveAll<DbContextOptions<OrderingDbContext>>();
        builder.Services.RemoveAll<IDbContextOptionsConfiguration<OrderingDbContext>>();
        OrderingSaveFailureInterceptor saveFailure = new OrderingSaveFailureInterceptor();
        builder.Services.AddDbContext<OrderingDbContext>(options =>
        {
            options.UseSqlite(connection);
            options.ReplaceService<IModelCustomizer, OrderSqliteModelCustomizer>();
            options.AddInterceptors(saveFailure);
        });
        builder.Services.AddAuthentication("OrderingTest")
            .AddScheme<AuthenticationSchemeOptions, OrderingTestAuthenticationHandler>("OrderingTest", options => { });
        builder.Services.AddAuthorization();
        configure?.Invoke(builder.Services);
        WebApplication app = builder.Build();
        app.UseMiddleware<GlobalExceptionMiddleware>();
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapControllers();
        await app.StartAsync();
        await using (AsyncServiceScope scope = app.Services.CreateAsyncScope())
        {
            OrderingDbContext db = scope.ServiceProvider.GetRequiredService<OrderingDbContext>();
            await db.Database.EnsureCreatedAsync();
        }

        return new OrderingHttpTestApp(app, connection, saveFailure);
    }

    public void SetCashPayment(Guid orderId)
    {
        _app.Configuration[$"OrderingPayments:Fixtures:{orderId:D}:TransactionMethodType"] = "CASH";
        _app.Configuration[$"OrderingPayments:Fixtures:{orderId:D}:PaymentStatus"] = "PENDING";
    }

    public async Task<HttpResponseMessage> SendAsync(HttpMethod method, string path,
        Guid? actor = null, object? body = null, string? role = null)
    {
        using HttpRequestMessage request = new HttpRequestMessage(method, path);
        if (actor.HasValue)
        {
            request.Headers.Add("X-Test-Actor", actor.Value.ToString());
        }

        if (role != null)
        {
            request.Headers.Add("X-Test-Role", role);
        }

        if (body != null)
        {
            request.Content = JsonContent.Create(body);
        }

        return await _client.SendAsync(request);
    }

    public async Task<T> WithDatabaseAsync<T>(Func<OrderingDbContext, Task<T>> action)
    {
        await using AsyncServiceScope scope = _app.Services.CreateAsyncScope();
        OrderingDbContext db = scope.ServiceProvider.GetRequiredService<OrderingDbContext>();
        return await action(db);
    }

    public async ValueTask DisposeAsync()
    {
        _client.Dispose();
        await _app.DisposeAsync();
        await _connection.DisposeAsync();
    }
}

internal sealed class OrderingTestAuthenticationHandler : AuthenticationHandler<AuthenticationSchemeOptions>
{
    public OrderingTestAuthenticationHandler(IOptionsMonitor<AuthenticationSchemeOptions> options,
        ILoggerFactory logger, UrlEncoder encoder) : base(options, logger, encoder)
    {
    }

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        string subject = Request.Headers["X-Test-Actor"].ToString();
        if (!Guid.TryParse(subject, out Guid actorId))
        {
            return Task.FromResult(AuthenticateResult.NoResult());
        }

        List<Claim> claims = new List<Claim> { new Claim("sub", actorId.ToString()) };
        string role = Request.Headers["X-Test-Role"].ToString();
        if (!string.IsNullOrWhiteSpace(role))
        {
            claims.Add(new Claim("role", role));
        }

        ClaimsIdentity identity = new ClaimsIdentity(claims, Scheme.Name, "sub", "role");
        AuthenticationTicket ticket = new AuthenticationTicket(new ClaimsPrincipal(identity), Scheme.Name);
        return Task.FromResult(AuthenticateResult.Success(ticket));
    }
}

internal sealed class OrderingSaveFailureInterceptor : SaveChangesInterceptor
{
    public bool FailWrites { get; set; }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        if (FailWrites)
        {
            throw new InvalidOperationException("Simulated order persistence failure.");
        }

        return ValueTask.FromResult(result);
    }
}
