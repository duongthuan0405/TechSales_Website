using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Encodings.Web;
using System.Text.Json;
using CommonModule.Application.Behaviors;
using CommonModule.Presentation.Middlewares;
using FluentValidation;
using MediatR;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using PaymentRefundModule.Application.Ports;
using PaymentRefundModule.Application.Repositories;
using PaymentRefundModule.Application.Services;
using PaymentRefundModule.Application.Services.Payments;
using PaymentRefundModule.Domain.Entities;
using PaymentRefundModule.Domain.Enums;
using PaymentRefundModule.Presentation.Controllers;
using Xunit;

namespace PaymentRefundModule.Tests;

public sealed class CheckoutPaymentByRefHttpTests
{
    private const string Route = "/api/payments/checkout/by-ref";

    [Theory]
    [InlineData("ORDER")]
    [InlineData("REPAIR")]
    [InlineData(" order ")]
    public async Task UsesAuthenticatedOwnerTypeAndReferenceToCheckoutExistingPending(string type)
    {
        Fixture fixture = new Fixture(type.Trim().Equals("REPAIR", StringComparison.OrdinalIgnoreCase)
            ? PaymentType.REPAIR : PaymentType.ORDER);
        // Same UUID in another module must not select a Payment of the other type.
        fixture.Rows.Add(new Payment(fixture.Type == PaymentType.ORDER ? PaymentType.REPAIR : PaymentType.ORDER,
            fixture.ReferenceId, Guid.NewGuid(), 10000));
        using TestServer server = fixture.CreateServer();
        using HttpClient client = fixture.Client(server);
        using HttpResponseMessage response = await client.PostAsJsonAsync(Route, new { type, refId = fixture.ReferenceId });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using JsonDocument result = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(fixture.Payment.Id, result.RootElement.GetProperty("data").GetProperty("paymentId").GetGuid());
        Assert.Equal("https://gateway.example/checkout", result.RootElement.GetProperty("data").GetProperty("paymentUrl").GetString());
        Assert.Equal(fixture.Type, fixture.QueriedType);
        Assert.Equal(Fixture.Actor, fixture.QueriedCustomer);
        Assert.Equal(1, fixture.CheckoutCalls);
    }

    [Theory]
    [InlineData("missing", 404)]
    [InlineData("foreign", 403)]
    [InlineData("cancelled", 409)]
    [InlineData("no-amount", 409)]
    [InlineData("paid", 409)]
    [InlineData("multiple-pending", 409)]
    [InlineData("no-payment", 409)]
    [InlineData("amount-changed", 409)]
    [InlineData("cash", 422)]
    public async Task InvalidReferenceOrPaymentNeverCallsGateway(string scenario, int status)
    {
        Fixture fixture = new Fixture();
        if (scenario == "missing")
        {
            fixture.Exists = false;
        }
        if (scenario == "foreign")
        {
            fixture.Owner = Guid.NewGuid();
        }
        if (scenario == "cancelled")
        {
            fixture.Cancelled = true;
        }
        if (scenario == "no-amount")
        {
            fixture.ReferenceAmount = null;
        }
        if (scenario == "paid")
        {
            fixture.Payment.ConfirmOnline("123456");
        }
        if (scenario == "multiple-pending")
        {
            fixture.Rows.Add(new Payment(fixture.Type, fixture.ReferenceId,
                fixture.Payment.TransactionMethodId, 10000, fixture.Payment.TransactionMethod));
        }
        if (scenario == "no-payment")
        {
            fixture.Rows.Clear();
        }
        if (scenario == "amount-changed")
        {
            fixture.ReferenceAmount = 20000;
        }
        if (scenario == "cash")
        {
            fixture.Payment.TransactionMethod!.Type = TransactionMethodType.CASH;
        }
        using TestServer server = fixture.CreateServer();
        using HttpClient client = fixture.Client(server);
        using HttpResponseMessage response = await client.PostAsJsonAsync(Route,
            new { type = "ORDER", refId = fixture.ReferenceId, customerId = fixture.Owner });
        Assert.Equal(status, (int)response.StatusCode);
        Assert.Equal(0, fixture.CheckoutCalls);
        Assert.Equal(0, fixture.QueryCalls);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("0")]
    [InlineData("OTHER")]
    public async Task InvalidTypeIsRejectedBeforeReadingReference(string? type)
    {
        Fixture fixture = new Fixture();
        using TestServer server = fixture.CreateServer();
        using HttpClient client = fixture.Client(server);
        using HttpResponseMessage response = await client.PostAsJsonAsync(Route, new { type, refId = fixture.ReferenceId });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(0, fixture.ReferenceQueries);
    }

    [Fact]
    public async Task EmptyReferenceIsRejected()
    {
        Fixture fixture = new Fixture();
        using TestServer server = fixture.CreateServer();
        using HttpClient client = fixture.Client(server);
        using HttpResponseMessage response = await client.PostAsJsonAsync(Route, new { type = "ORDER", refId = Guid.Empty });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(0, fixture.ReferenceQueries);
    }

    [Fact]
    public async Task AnonymousCannotCheckout()
    {
        Fixture fixture = new Fixture();
        using TestServer server = fixture.CreateServer();
        using HttpClient client = server.CreateClient();
        using HttpResponseMessage response = await client.PostAsJsonAsync(Route, new { type = "ORDER", refId = fixture.ReferenceId });
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal(0, fixture.ReferenceQueries);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ExistingUrlIsQueriedAndExpiredAttemptReturnsReplacementId(bool failed)
    {
        Fixture fixture = new Fixture();
        fixture.Payment.SetPaymentUrl("https://gateway.example/old");
        fixture.QueryStatus = failed ? GatewayPaymentStatus.Failed : GatewayPaymentStatus.Pending;
        using TestServer server = fixture.CreateServer();
        using HttpClient client = fixture.Client(server);
        using HttpResponseMessage response = await client.PostAsJsonAsync(Route, new { type = "ORDER", refId = fixture.ReferenceId });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using JsonDocument result = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Guid paymentId = result.RootElement.GetProperty("data").GetProperty("paymentId").GetGuid();
        Assert.Equal(failed, paymentId != fixture.Payment.Id);
        Assert.Equal(1, fixture.QueryCalls);
        Assert.Equal(failed ? 1 : 0, fixture.CheckoutCalls);
    }

    private sealed class Fixture : IPaymentReferenceQuery, IPaymentRepository, IExecuteAtomically,
        IPaymentLockService, IOrderOwnershipPort, IRepairOwnershipPort, IPaymentAmountPort,
        IPaymentGatewayFactory, IPaymentGatewayStrategy
    {
        public static readonly Guid Actor = Guid.Parse("8d01ec19-1174-4915-a82e-ff226f80c8e0");
        public PaymentType Type { get; }
        public Guid ReferenceId { get; } = Guid.NewGuid();
        public Payment Payment { get; }
        public List<Payment> Rows { get; } = new List<Payment>();
        public Guid Owner { get; set; } = Actor;
        public bool Exists { get; set; } = true;
        public bool Cancelled { get; set; }
        public long? ReferenceAmount { get; set; } = 10000;
        public PaymentType? QueriedType { get; private set; }
        public Guid QueriedCustomer { get; private set; }
        public int ReferenceQueries { get; private set; }
        public int CheckoutCalls { get; private set; }
        public int QueryCalls { get; private set; }
        public GatewayPaymentStatus QueryStatus { get; set; } = GatewayPaymentStatus.Pending;
        public string GatewayCode => "VNPAY";
        private bool _inTransaction;

        public Fixture(PaymentType type = PaymentType.ORDER)
        {
            Type = type;
            Guid methodId = Guid.NewGuid();
            Payment = new Payment(type, ReferenceId, methodId, 10000,
                new TransactionMethod(methodId, "VNPay", TransactionMethodType.ONLINE, "VNPAY"));
            Rows.Add(Payment);
        }

        public TestServer CreateServer()
        {
            return new TestServer(new WebHostBuilder().ConfigureServices(services =>
            {
                services.AddLogging();
                services.AddAuthentication("Test").AddScheme<AuthenticationSchemeOptions, Authentication>("Test", _ => { });
                services.AddAuthorization();
                services.AddControllers().AddApplicationPart(typeof(PaymentController).Assembly);
                services.AddMediatR(options => options.RegisterServicesFromAssembly(typeof(PaymentController).Assembly));
                services.AddValidatorsFromAssembly(typeof(PaymentController).Assembly, includeInternalTypes: true);
                services.AddTransient(typeof(IPipelineBehavior<,>), typeof(ValidationBehavior<,>));
                services.AddTransient<GlobalExceptionMiddleware>();
                services.AddSingleton<IPaymentReferenceQuery>(this);
                services.AddSingleton<IPaymentRepository>(this);
                services.AddSingleton<IExecuteAtomically>(this);
                services.AddSingleton<IPaymentLockService>(this);
                services.AddSingleton<IOrderOwnershipPort>(this);
                services.AddSingleton<IRepairOwnershipPort>(this);
                services.AddSingleton<IPaymentAmountPort>(this);
                services.AddSingleton<IPaymentGatewayFactory>(this);
                services.AddScoped<PaymentOwnershipService>();
                services.AddScoped<PaymentCheckoutService>();
            }).Configure(app =>
            {
                app.UseMiddleware<GlobalExceptionMiddleware>();
                app.UseRouting();
                app.UseAuthentication();
                app.UseAuthorization();
                app.UseEndpoints(endpoints => endpoints.MapControllers());
            }));
        }

        public HttpClient Client(TestServer server)
        {
            HttpClient client = server.CreateClient();
            client.DefaultRequestHeaders.Add("TestAuth", "true");
            return client;
        }

        public Task<PaymentReferenceSnapshot?> GetAsync(PaymentType type, Guid refId, Guid customerId, CancellationToken cancellationToken = default)
        {
            ReferenceQueries++;
            QueriedType = type;
            QueriedCustomer = customerId;
            return Task.FromResult<PaymentReferenceSnapshot?>(Exists && refId == ReferenceId
                ? new PaymentReferenceSnapshot(customerId == Owner, Cancelled, ReferenceAmount) : null);
        }
        public Task<Payment?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) => Task.FromResult(Rows.SingleOrDefault(item => item.Id == id));
        public Task<Payment?> GetByIdForUpdateAsync(Guid id, CancellationToken cancellationToken = default) => GetByIdAsync(id, cancellationToken);
        public Task<List<Payment>> GetByRefIdAsync(Guid refId, PaymentType type, CancellationToken cancellationToken = default)
        {
            return Task.FromResult(Rows.Where(item => item.Type == type && (item.OrderId == refId || item.RepairRequestId == refId)).ToList());
        }
        public Task UpdateAsync(Payment payment, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task AddAsync(Payment payment, CancellationToken cancellationToken = default)
        {
            Rows.Add(payment);
            return Task.CompletedTask;
        }
        public Task<List<Payment>> GetAllAsync(CancellationToken cancellationToken = default) => Task.FromResult(Rows.ToList());
        public Task<(List<Payment> Items, int TotalCount)> GetPageAsync(int pageNumber, int pageSize,
            PaymentType? type, TransactionStatus? status, Guid? refId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public async Task<T> ExecuteAtomicallyAsync<T>(Func<Task<T>> mainTask, CancellationToken cancellationToken = default)
        {
            Assert.False(_inTransaction); // The new UC and checkout service must not nest DB transactions.
            _inTransaction = true;
            try
            {
                return await mainTask();
            }
            finally
            {
                _inTransaction = false;
            }
        }
        public Task<bool> TryLockReferenceAsync(PaymentType type, Guid refId, CancellationToken cancellationToken = default)
        {
            Assert.True(_inTransaction);
            return Task.FromResult(true);
        }
        public Task LockReferenceAsync(PaymentType type, Guid refId, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task<bool> IsOwnedByCustomerAsync(Guid refId, Guid customerId, CancellationToken cancellationToken = default) => Task.FromResult(Exists && refId == ReferenceId && customerId == Owner);
        public Task<long> GetAmountAsync(PaymentType type, Guid refId, CancellationToken cancellationToken = default) => Task.FromResult(ReferenceAmount!.Value);
        public Task<IPaymentGatewayStrategy> GetStrategyAsync(Guid transactionMethodId, CancellationToken cancellationToken = default) => Task.FromResult<IPaymentGatewayStrategy>(this);
        public Task<GatewayPaymentResult> QueryAsync(Payment payment, CancellationToken cancellationToken = default)
        {
            QueryCalls++;
            return Task.FromResult(new GatewayPaymentResult(QueryStatus, "123456"));
        }
        public Task<PaymentCheckoutResult> CheckoutAsync(PaymentCheckoutRequest request, CancellationToken cancellationToken = default)
        {
            CheckoutCalls++;
            return Task.FromResult(new PaymentCheckoutResult("https://gateway.example/checkout"));
        }
    }

    private sealed class Authentication : AuthenticationHandler<AuthenticationSchemeOptions>
    {
        public Authentication(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder)
            : base(options, logger, encoder) { }

        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            if (!Request.Headers.ContainsKey("TestAuth"))
            {
                return Task.FromResult(AuthenticateResult.NoResult());
            }
            ClaimsIdentity identity = new ClaimsIdentity(new[] { new Claim("sub", Fixture.Actor.ToString()) }, "Test");
            return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), "Test")));
        }
    }
}
