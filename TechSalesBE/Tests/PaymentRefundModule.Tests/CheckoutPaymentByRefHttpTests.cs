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

    [Theory]
    [InlineData(null, 401)]
    [InlineData("Customer", 403)]
    [InlineData("Staff", 200)]
    [InlineData("Business Admin", 200)]
    [InlineData("Technical Admin", 200)]
    public async Task Management_checkout_requires_order_manager_and_resolves_actual_customer(string? role, int expected)
    {
        Fixture fixture = new Fixture { Owner = Guid.NewGuid() };
        using TestServer server = fixture.CreateServer();
        using HttpClient client = fixture.Client(server);
        if (role == null)
        {
            client.DefaultRequestHeaders.Remove("TestAuth");
        }
        else
        {
            client.DefaultRequestHeaders.Add("TestRole", role);
        }
        using HttpResponseMessage response = await client.PostAsJsonAsync("/api/admin/payments/checkout/by-ref", new { type = fixture.Type.ToString(), refId = fixture.ReferenceId });
        Assert.Equal(expected, (int)response.StatusCode);
        if (expected == 200)
        {
            Assert.Equal(fixture.Owner, fixture.QueriedCustomer);
            Assert.NotEqual(Fixture.Actor, fixture.QueriedCustomer);
            Assert.Equal(1, fixture.CheckoutCalls);
        }
        else
        {
            Assert.Equal(0, fixture.CheckoutCalls);
        }
    }

    [Theory]
    [InlineData("cancelled", 409)]
    [InlineData("paid", 409)]
    [InlineData("missing", 404)]
    [InlineData("amount-changed", 409)]
    public async Task Management_checkout_blocks_invalid_orders(string scenario, int expected)
    {
        Fixture fixture = new Fixture { Owner = Guid.NewGuid() };
        if (scenario == "cancelled") { fixture.Cancelled = true; }
        if (scenario == "missing") { fixture.Exists = false; }
        if (scenario == "paid") { fixture.Payment.ConfirmOnline("123456"); }
        if (scenario == "amount-changed") { fixture.ReferenceAmount = 20000; }
        using TestServer server = fixture.CreateServer();
        using HttpClient client = fixture.Client(server);
        client.DefaultRequestHeaders.Add("TestRole", "Staff");
        using HttpResponseMessage response = await client.PostAsJsonAsync("/api/admin/payments/checkout/by-ref", new { type = fixture.Type.ToString(), refId = fixture.ReferenceId });
        Assert.Equal(expected, (int)response.StatusCode);
        Assert.Equal(0, fixture.CheckoutCalls);
    }

    [Fact]
    public async Task Staff_can_switch_unpaid_cash_order_to_online_checkout_at_counter()
    {
        Fixture fixture = new Fixture { Owner = Guid.NewGuid() };
        TransactionMethod cash = new TransactionMethod(Guid.NewGuid(), "Cash", TransactionMethodType.CASH, "CASH");
        fixture.Methods.Add(cash);
        Payment original = new Payment(PaymentType.ORDER, fixture.ReferenceId, cash.Id, 10000, cash);
        fixture.Rows.Clear();
        fixture.Rows.Add(original);
        using TestServer server = fixture.CreateServer();
        using HttpClient client = fixture.Client(server);
        client.DefaultRequestHeaders.Add("TestRole", "Staff");
        using HttpResponseMessage response = await client.PostAsJsonAsync("/api/admin/payments/checkout/by-ref",
            new { type = fixture.Type.ToString(), refId = fixture.ReferenceId, transactionMethodId = fixture.Payment.TransactionMethodId });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(TransactionStatus.CANCELLED, original.Status);
        Assert.Single(fixture.Rows, row => row.Status == TransactionStatus.PENDING);
        Assert.Equal(1, fixture.CheckoutCalls);
    }

    [Fact]
    public async Task Staff_checkout_reuses_active_url_without_creating_another_payment()
    {
        Fixture fixture = new Fixture { Owner = Guid.NewGuid() };
        fixture.Payment.SetPaymentUrl("https://gateway.example/live");
        using TestServer server = fixture.CreateServer();
        using HttpClient client = fixture.Client(server);
        client.DefaultRequestHeaders.Add("TestRole", "Staff");
        using HttpResponseMessage response = await client.PostAsJsonAsync("/api/admin/payments/checkout/by-ref",
            new { type = fixture.Type.ToString(), refId = fixture.ReferenceId, transactionMethodId = fixture.Payment.TransactionMethodId });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(1, fixture.QueryCalls);
        Assert.Equal(0, fixture.CheckoutCalls);
        Assert.Single(fixture.Rows);
    }

    [Theory]
    [InlineData(null, 401)]
    [InlineData("Customer", 403)]
    [InlineData("Staff", 200)]
    [InlineData("Business Admin", 200)]
    [InlineData("Technical Admin", 200)]
    public async Task Management_can_replace_other_customers_online_payment_with_cash(string? role, int expected)
    {
        Fixture fixture = new Fixture { Owner = Guid.NewGuid() };
        TransactionMethod cash = new TransactionMethod(Guid.NewGuid(), "Cash", TransactionMethodType.CASH, "CASH");
        fixture.Methods.Add(cash);
        using TestServer server = fixture.CreateServer();
        using HttpClient client = fixture.Client(server);
        if (role == null)
        {
            client.DefaultRequestHeaders.Remove("TestAuth");
        }
        else
        {
            client.DefaultRequestHeaders.Add("TestRole", role);
        }
        using HttpResponseMessage response = await client.PostAsJsonAsync("/api/admin/payments/replace",
            new { type = fixture.Type.ToString(), refId = fixture.ReferenceId, transactionMethodId = cash.Id });
        Assert.Equal(expected, (int)response.StatusCode);
        if (expected == 200)
        {
            Assert.Equal(TransactionStatus.CANCELLED, fixture.Payment.Status);
            Assert.Equal(cash.Id, Assert.Single(fixture.Rows, row => row.Status == TransactionStatus.PENDING).TransactionMethodId);
        }
        else
        {
            Assert.Single(fixture.Rows);
            Assert.Equal(TransactionStatus.PENDING, fixture.Payment.Status);
        }
        Assert.Equal(0, fixture.CheckoutCalls);
    }

    [Theory]
    [InlineData("Pending", 409)]
    [InlineData("Unknown", 409)]
    [InlineData("Success", 409)]
    [InlineData("Failed", 200)]
    public async Task Management_replace_uses_gateway_reconciliation_for_issued_online_url(string gatewayStatus, int expected)
    {
        Fixture fixture = new Fixture { Owner = Guid.NewGuid(), QueryStatus = Enum.Parse<GatewayPaymentStatus>(gatewayStatus) };
        fixture.Payment.SetPaymentUrl("https://gateway.example/live");
        TransactionMethod cash = new TransactionMethod(Guid.NewGuid(), "Cash", TransactionMethodType.CASH, "CASH");
        fixture.Methods.Add(cash);
        using TestServer server = fixture.CreateServer();
        using HttpClient client = fixture.Client(server);
        client.DefaultRequestHeaders.Add("TestRole", "Staff");
        using HttpResponseMessage response = await client.PostAsJsonAsync("/api/admin/payments/replace",
            new { type = fixture.Type.ToString(), refId = fixture.ReferenceId, transactionMethodId = cash.Id });
        Assert.Equal(expected, (int)response.StatusCode);
        Assert.Equal(1, fixture.QueryCalls);
        Assert.Equal(expected == 200 ? 2 : 1, fixture.Rows.Count);
        if (gatewayStatus == "Success")
        {
            Assert.Equal(TransactionStatus.SUCCESS, fixture.Payment.Status);
        }
    }

    [Theory]
    [InlineData(false, true, 409)]
    [InlineData(true, false, 404)]
    public async Task Management_replace_blocks_cancelled_or_missing_order(bool missing, bool cancelled, int expected)
    {
        Fixture fixture = new Fixture { Exists = !missing, Cancelled = cancelled };
        using TestServer server = fixture.CreateServer();
        using HttpClient client = fixture.Client(server);
        client.DefaultRequestHeaders.Add("TestRole", "Staff");
        using HttpResponseMessage response = await client.PostAsJsonAsync("/api/admin/payments/replace",
            new { type = fixture.Type.ToString(), refId = fixture.ReferenceId, transactionMethodId = fixture.Payment.TransactionMethodId });
        Assert.Equal(expected, (int)response.StatusCode);
        Assert.Single(fixture.Rows);
    }

    [Theory]
    [InlineData("replace")]
    [InlineData("checkout/by-ref")]
    public async Task Management_generic_api_supports_repair_without_selecting_same_id_order_payment(string operation)
    {
        Fixture fixture = new Fixture(PaymentType.REPAIR) { Owner = Guid.NewGuid() };
        Payment orderPayment = new Payment(PaymentType.ORDER, fixture.ReferenceId, fixture.Payment.TransactionMethodId,
            10000, fixture.Payment.TransactionMethod);
        orderPayment.ConfirmOnline("ORDER-PAID");
        fixture.Rows.Add(orderPayment);
        TransactionMethod cash = new TransactionMethod(Guid.NewGuid(), "Cash", TransactionMethodType.CASH, "CASH");
        fixture.Methods.Add(cash);
        using TestServer server = fixture.CreateServer();
        using HttpClient client = fixture.Client(server);
        client.DefaultRequestHeaders.Add("TestRole", "Staff");
        object body;
        if (operation == "replace")
        {
            body = new { type = "REPAIR", refId = fixture.ReferenceId, transactionMethodId = cash.Id };
        }
        else
        {
            body = new { type = "REPAIR", refId = fixture.ReferenceId };
        }
        using HttpResponseMessage response = await client.PostAsJsonAsync("/api/admin/payments/" + operation, body);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(TransactionStatus.SUCCESS, orderPayment.Status);
        Assert.Single(fixture.Rows, row => row.Type == PaymentType.REPAIR && row.Status == TransactionStatus.PENDING);
        if (operation == "checkout/by-ref")
        {
            Assert.Equal(PaymentType.REPAIR, fixture.QueriedType);
            Assert.Equal(fixture.Owner, fixture.QueriedCustomer);
        }
    }

    [Theory]
    [InlineData("replace")]
    [InlineData("checkout/by-ref")]
    public async Task Management_repair_without_finalized_fee_is_rejected(string operation)
    {
        Fixture fixture = new Fixture(PaymentType.REPAIR) { Owner = Guid.NewGuid(), ReferenceAmount = null };
        using TestServer server = fixture.CreateServer();
        using HttpClient client = fixture.Client(server);
        client.DefaultRequestHeaders.Add("TestRole", "Staff");
        using HttpResponseMessage response = await client.PostAsJsonAsync("/api/admin/payments/" + operation,
            new { type = "REPAIR", refId = fixture.ReferenceId, transactionMethodId = fixture.Payment.TransactionMethodId });
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(0, fixture.CheckoutCalls);
        Assert.Single(fixture.Rows);
    }

    [Theory]
    [InlineData("replace")]
    [InlineData("checkout/by-ref")]
    public async Task Management_generic_api_rejects_invalid_type(string operation)
    {
        Fixture fixture = new Fixture();
        using TestServer server = fixture.CreateServer();
        using HttpClient client = fixture.Client(server);
        client.DefaultRequestHeaders.Add("TestRole", "Staff");
        using HttpResponseMessage response = await client.PostAsJsonAsync("/api/admin/payments/" + operation,
            new { type = "OTHER", refId = fixture.ReferenceId, transactionMethodId = fixture.Payment.TransactionMethodId });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(0, fixture.CheckoutCalls);
        Assert.Single(fixture.Rows);
    }

    [Theory]
    [InlineData("ORDER", false)]
    [InlineData("ORDER", true)]
    [InlineData("REPAIR", false)]
    [InlineData("REPAIR", true)]
    public async Task Staff_explicitly_creates_payment_and_repeat_does_not_duplicate(string type, bool cash)
    {
        Fixture fixture = new Fixture(Enum.Parse<PaymentType>(type)) { Owner = Guid.NewGuid() };
        fixture.Rows.Clear();
        Guid methodId = fixture.Payment.TransactionMethodId;
        if (cash)
        {
            TransactionMethod method = new TransactionMethod(Guid.NewGuid(), "Cash", TransactionMethodType.CASH, "CASH");
            fixture.Methods.Add(method);
            methodId = method.Id;
        }
        using TestServer server = fixture.CreateServer();
        using HttpClient client = fixture.Client(server);
        client.DefaultRequestHeaders.Add("TestRole", "Staff");
        var body = new { type, refId = fixture.ReferenceId, transactionMethodId = methodId };
        using HttpResponseMessage response = await client.PostAsJsonAsync("/api/admin/payments", body);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Payment payment = Assert.Single(fixture.Rows);
        Assert.Equal(fixture.Type, payment.Type);
        Assert.Equal(TransactionStatus.PENDING, payment.Status);
        Assert.Equal(0, fixture.CheckoutCalls);
        using HttpResponseMessage retry = await client.PostAsJsonAsync("/api/admin/payments", body);
        Assert.Equal(HttpStatusCode.Conflict, retry.StatusCode);
        Assert.Single(fixture.Rows);
    }

    [Fact]
    public async Task Staff_cannot_create_payment_for_unready_repair()
    {
        Fixture fixture = new Fixture(PaymentType.REPAIR) { ReferenceAmount = null };
        fixture.Rows.Clear();
        using TestServer server = fixture.CreateServer();
        using HttpClient client = fixture.Client(server);
        client.DefaultRequestHeaders.Add("TestRole", "Staff");
        using HttpResponseMessage response = await client.PostAsJsonAsync("/api/admin/payments",
            new { type = "REPAIR", refId = fixture.ReferenceId, transactionMethodId = fixture.Payment.TransactionMethodId });
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Empty(fixture.Rows);
    }

    private sealed class Fixture : IPaymentReferenceQuery, IPaymentRepository, IExecuteAtomically,
        IPaymentLockService, IOrderOwnershipPort, IRepairOwnershipPort, IPaymentAmountPort,
        IPaymentGatewayFactory, IPaymentGatewayStrategy, IManagedPaymentReferenceSource, ITransactionMethodRepository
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
        public List<TransactionMethod> Methods { get; } = new List<TransactionMethod>();
        private bool _inTransaction;

        public Fixture(PaymentType type = PaymentType.ORDER)
        {
            Type = type;
            Guid methodId = Guid.NewGuid();
            Payment = new Payment(type, ReferenceId, methodId, 10000,
                new TransactionMethod(methodId, "VNPay", TransactionMethodType.ONLINE, "VNPAY"));
            Rows.Add(Payment);
            Methods.Add(Payment.TransactionMethod!);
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
                services.AddScoped<PaymentCreationService>();
                services.AddSingleton<IManagedPaymentReferenceSource>(this);
                services.AddSingleton<ITransactionMethodRepository>(this);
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

        Task<ManagedPaymentReferenceSource?> IManagedPaymentReferenceSource.GetAsync(PaymentType type, Guid refId, CancellationToken cancellationToken)
        {
            ManagedPaymentReferenceSource? result = null;
            if (Exists && refId == ReferenceId && type == Type)
            {
                result = new ManagedPaymentReferenceSource(refId, Owner, ReferenceAmount, Cancelled);
            }
            return Task.FromResult(result);
        }
        Task<TransactionMethod?> ITransactionMethodRepository.GetByIdAsync(Guid id, CancellationToken cancellationToken)
        {
            return Task.FromResult(Methods.SingleOrDefault(method => method.Id == id));
        }
        Task<List<TransactionMethod>> ITransactionMethodRepository.GetAllAsync(CancellationToken cancellationToken) => Task.FromResult(Methods.ToList());
        public Task<bool> AnyAsync(CancellationToken cancellationToken = default) => Task.FromResult(Methods.Count > 0);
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
            List<Claim> claims = new List<Claim> { new Claim("sub", Fixture.Actor.ToString()) };
            if (Request.Headers.TryGetValue("TestRole", out var role))
            {
                claims.Add(new Claim(ClaimTypes.Role, role.ToString()));
            }
            ClaimsIdentity identity = new ClaimsIdentity(claims, "Test");
            return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), "Test")));
        }
    }
}
