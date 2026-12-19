using System.Net.Http.Json;
using System.Net;
using System.Security.Claims;
using System.Text.Encodings.Web;
using CommonModule.BusinessExceptions;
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
using PaymentRefundModule.Application.UseCases.GetPaymentsForStaff;
using PaymentRefundModule.Application.UseCases.GetPayments;
using PaymentRefundModule.Application.UseCases.GetPaymentByRefId;
using PaymentRefundModule.Application.UseCases.CreatePayment;
using PaymentRefundModule.Domain.Entities;
using PaymentRefundModule.Domain.Enums;
using PaymentRefundModule.Presentation.Controllers;
using Xunit;

namespace PaymentRefundModule.Tests;

public sealed class PaymentAccessTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Reference_summary_includes_success_outside_the_filtered_history_page(bool management)
    {
        Guid reference = Guid.NewGuid();
        Guid methodId = Guid.NewGuid();
        TransactionMethod method = new TransactionMethod(methodId, "Cash", TransactionMethodType.CASH, "CASH");
        Payment paid = new Payment(PaymentType.ORDER, reference, methodId, 100000, method);
        paid.ConfirmCash(TransactionMethodType.CASH);
        Payment cancelled = new Payment(PaymentType.ORDER, reference, methodId, 100000, method);
        cancelled.CancelForReplacement(TransactionMethodType.CASH);
        Repository repository = new Repository(new List<Payment> { paid, cancelled });
        if (management)
        {
            var result = await new GetPaymentsForStaff_UCHandler(repository).Handle(
                new GetPaymentsForStaff_UCInput(2, 1, "ORDER", "CANCELLED", reference), default);
            Assert.Equal("SUCCESS", result.OverallStatus);
            Assert.Empty(result.Items);
            Assert.Equal(1, result.TotalCount);
        }
        else
        {
            Ownership ownership = new Ownership(true, reference);
            var result = await new GetPayments_UCHandler(repository, new PaymentOwnershipService(ownership, ownership)).Handle(
                new GetPayments_UCInput(Guid.NewGuid(), 2, 1, "ORDER", "CANCELLED", reference), default);
            Assert.Equal("SUCCESS", result.OverallStatus);
            Assert.Empty(result.Items);
            Assert.Equal(1, result.TotalCount);
        }
    }

    [Fact]
    public async Task Reference_summary_never_exposes_foreign_receipts_or_another_payment_type()
    {
        Guid reference = Guid.NewGuid();
        Guid methodId = Guid.NewGuid();
        TransactionMethod method = new TransactionMethod(methodId, "Cash", TransactionMethodType.CASH, "CASH");
        Payment repair = new Payment(PaymentType.REPAIR, reference, methodId, 100000, method);
        repair.ConfirmCash(TransactionMethodType.CASH);
        Payment order = new Payment(PaymentType.ORDER, reference, methodId, 100000, method);
        Repository repository = new Repository(new List<Payment> { repair, order });
        Ownership ownership = new Ownership(true, reference);
        var result = await new GetPayments_UCHandler(repository, new PaymentOwnershipService(ownership, ownership)).Handle(
            new GetPayments_UCInput(Guid.NewGuid(), Type: "ORDER", RefId: reference), default);
        Assert.Equal("PENDING", result.OverallStatus);

        Ownership foreign = new Ownership(false);
        var hidden = await new GetPayments_UCHandler(repository, new PaymentOwnershipService(foreign, foreign)).Handle(
            new GetPayments_UCInput(Guid.NewGuid(), Type: "REPAIR", RefId: reference), default);
        Assert.Equal("NOT_CREATED", hidden.OverallStatus);
        Assert.Empty(hidden.Items);
    }

    [Theory]
    [InlineData("ORDER", true)]
    [InlineData("repair", true)]
    [InlineData(" order ", true)]
    [InlineData(null, false)]
    [InlineData("", false)]
    [InlineData("0", false)]
    [InlineData("1", false)]
    [InlineData("OTHER", false)]
    public void CreatePaymentAcceptsOnlyNamedStringTypes(string? type, bool expected)
    {
        CreatePayment_UCInput_Validator validator = new CreatePayment_UCInput_Validator();
        Assert.Equal(expected, validator.Validate(new CreatePayment_UCInput(Guid.NewGuid(), type,
            Guid.NewGuid(), Guid.NewGuid())).IsValid);
        if (expected)
        {
            Assert.True(Enum.IsDefined(PaymentInputParser.RequiredType(type)));
        }
    }

    [Fact]
    public async Task CustomerPaginationCountsOnlyOwnedMatchingPayments()
    {
        Guid ownedRef = Guid.NewGuid();
        Payment first = new Payment(PaymentType.ORDER, ownedRef, Guid.NewGuid(), 100_000);
        Payment second = new Payment(PaymentType.ORDER, ownedRef, Guid.NewGuid(), 100_000);
        Payment foreign = new Payment(PaymentType.ORDER, Guid.NewGuid(), Guid.NewGuid(), 100_000);
        Payment repair = new Payment(PaymentType.REPAIR, ownedRef, Guid.NewGuid(), 100_000);
        Repository repository = new Repository(new List<Payment> { foreign, first, repair, second });
        Ownership ownership = new Ownership(true, ownedRef);
        GetPayments_UCHandler handler = new GetPayments_UCHandler(repository, new PaymentOwnershipService(ownership, ownership));
        GetPayments_UCOutput output = await handler.Handle(new GetPayments_UCInput(Guid.NewGuid(),
            2, 1, "ORDER", "PENDING"), CancellationToken.None);
        Assert.Equal(2, output.TotalCount);
        Assert.Equal(2, output.PageNumber);
        Assert.Single(output.Items);
        Assert.Equal(first.Id, output.Items[0].Id);
        GetPayments_UCOutput empty = await handler.Handle(new GetPayments_UCInput(Guid.NewGuid(),
            3, 1, "ORDER", "PENDING"), CancellationToken.None);
        Assert.Empty(empty.Items);
        Assert.Equal(2, empty.TotalCount);
        GetPayments_UCOutput noMatch = await handler.Handle(new GetPayments_UCInput(Guid.NewGuid(),
            1, 20, "ORDER", "FAILED"), CancellationToken.None);
        Assert.Empty(noMatch.Items);
        Assert.Equal(0, noMatch.TotalCount);
    }

    [Fact]
    public void CustomerListValidatorsRejectInvalidFiltersAndPages()
    {
        GetPayments_UCInput_Validator list = new GetPayments_UCInput_Validator();
        Assert.False(list.Validate(new GetPayments_UCInput(Guid.NewGuid(), 0)).IsValid);
        Assert.False(list.Validate(new GetPayments_UCInput(Guid.NewGuid(), 1, 101)).IsValid);
        Assert.False(list.Validate(new GetPayments_UCInput(Guid.NewGuid(), 1, 20, "99")).IsValid);
        Assert.False(list.Validate(new GetPayments_UCInput(Guid.NewGuid(), 1, 20, null, "99")).IsValid);
        Assert.False(list.Validate(new GetPayments_UCInput(Guid.NewGuid(), RefId: Guid.Empty)).IsValid);
        GetPaymentByRefId_UCInput_Validator byRef = new GetPaymentByRefId_UCInput_Validator();
        Assert.False(byRef.Validate(new GetPaymentByRefId_UCInput(Guid.NewGuid(), Guid.NewGuid(), null)).IsValid);
        Assert.False(byRef.Validate(new GetPaymentByRefId_UCInput(Guid.NewGuid(), Guid.NewGuid(), "ORDER", PageSize: 101)).IsValid);
        Assert.True(byRef.Validate(new GetPaymentByRefId_UCInput(Guid.NewGuid(), Guid.NewGuid(), "ORDER", Status: "PENDING")).IsValid);
    }

    [Theory]
    [InlineData(0, 20)]
    [InlineData(1, 0)]
    [InlineData(1, 101)]
    [InlineData(int.MaxValue, 100)]
    public void StaffListRejectsInvalidPagination(int pageNumber, int pageSize)
    {
        GetPaymentsForStaff_UCInput_Validator validator = new GetPaymentsForStaff_UCInput_Validator();
        Assert.False(validator.Validate(new GetPaymentsForStaff_UCInput(pageNumber, pageSize, null, null, null)).IsValid);
    }

    [Fact]
    public void StaffListValidatesFilters()
    {
        GetPaymentsForStaff_UCInput_Validator validator = new GetPaymentsForStaff_UCInput_Validator();
        Assert.False(validator.Validate(new GetPaymentsForStaff_UCInput(1, 20, "99", null, null)).IsValid);
        Assert.False(validator.Validate(new GetPaymentsForStaff_UCInput(1, 20, null, "99", null)).IsValid);
        Assert.False(validator.Validate(new GetPaymentsForStaff_UCInput(1, 20, null, null, Guid.Empty)).IsValid);
        Assert.True(validator.Validate(new GetPaymentsForStaff_UCInput(1, 20, "ORDER", "PENDING", Guid.NewGuid())).IsValid);
    }

    [Theory]
    [InlineData("Staff")]
    [InlineData("Business Admin")]
    [InlineData("Technical Admin")]
    public async Task StaffCanReadAnotherCustomersPayment(string role)
    {
        using TestServer server = CreateServer();
        using HttpClient client = server.CreateClient();
        client.DefaultRequestHeaders.Add("TestRole", role);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"/api/payments/{Repository.Payment.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"/api/payments/by-ref/{Repository.Payment.OrderId}?type=ORDER")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/admin/payments")).StatusCode);
    }

    [Fact]
    public async Task CustomerCannotBypassOwnerCheckOrReadStaffList()
    {
        using TestServer server = CreateServer();
        using HttpClient client = server.CreateClient();
        client.DefaultRequestHeaders.Add("TestRole", "Customer");
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync($"/api/payments/{Repository.Payment.Id}?canViewAll=true")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync($"/api/payments/by-ref/{Repository.Payment.OrderId}?type=ORDER&canViewAll=true")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/admin/payments")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsync($"/api/admin/payments/{Repository.Payment.Id}/confirm-cash", null)).StatusCode);
        string list = await client.GetStringAsync("/api/payments");
        Assert.DoesNotContain(Repository.Payment.Id.ToString(), list);
    }

    [Fact]
    public async Task OwnerCanReadPayment()
    {
        using TestServer server = CreateServer(true);
        using HttpClient client = server.CreateClient();
        client.DefaultRequestHeaders.Add("TestRole", "Customer");
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"/api/payments/{Repository.Payment.Id}")).StatusCode);
        Assert.Contains(Repository.Payment.Id.ToString(), await client.GetStringAsync("/api/payments"));
    }

    [Fact]
    public async Task AnonymousCannotReadPayments()
    {
        using TestServer server = CreateServer();
        using HttpClient client = server.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/admin/payments")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsync($"/api/admin/payments/{Repository.Payment.Id}/confirm-cash", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync($"/api/payments/{Repository.Payment.Id}")).StatusCode);
    }

    [Theory]
    [InlineData(null, HttpStatusCode.Unauthorized)]
    [InlineData("Customer", HttpStatusCode.Forbidden)]
    [InlineData("Staff", HttpStatusCode.OK)]
    [InlineData("Business Admin", HttpStatusCode.OK)]
    [InlineData("Technical Admin", HttpStatusCode.OK)]
    public async Task Refund_endpoints_require_management_roles(string? role, HttpStatusCode expected)
    {
        using TestServer server = CreateServer();
        using HttpClient client = server.CreateClient();
        if (role != null)
        {
            client.DefaultRequestHeaders.Add("TestRole", role);
        }
        Assert.Equal(expected, (await client.GetAsync("/api/admin/refunds")).StatusCode);
        Assert.Equal(expected, (await client.PostAsync($"/api/admin/refunds/returns/{Guid.NewGuid()}", null)).StatusCode);
        Assert.Equal(expected, (await client.PostAsJsonAsync($"/api/admin/refunds/{Guid.NewGuid()}/confirm-manual", new { Reference = "BANK-1" })).StatusCode);
    }

    private static TestServer CreateServer(bool isOwner = false)
    {
        return new TestServer(new WebHostBuilder().ConfigureServices(services =>
        {
            services.AddLogging();
            services.AddSingleton<IRefundManagementService, Refunds>();
            services.AddSingleton<IReturnRefundCreation, ReturnCreation>();
            services.AddAuthentication("Test").AddScheme<AuthenticationSchemeOptions, TestAuthentication>("Test", options => { });
            services.AddAuthorization();
            services.AddControllers().AddApplicationPart(typeof(PaymentController).Assembly);
            services.AddMediatR(options => options.RegisterServicesFromAssembly(typeof(PaymentController).Assembly));
            services.AddSingleton<IPaymentRepository, Repository>();
            services.AddSingleton<IOrderOwnershipPort>(new Ownership(isOwner));
            services.AddSingleton<IRepairOwnershipPort>(new Ownership(isOwner));
            services.AddScoped<PaymentOwnershipService>();
        }).Configure(app =>
        {
            app.Use(async (context, next) =>
            {
                try
                {
                    await next();
                }
                catch (BusinessException)
                {
                    context.Response.StatusCode = 403;
                }
            });
            app.UseRouting();
            app.UseAuthentication();
            app.UseAuthorization();
            app.UseEndpoints(endpoints => endpoints.MapControllers());
        }));
    }

    private sealed class TestAuthentication : AuthenticationHandler<AuthenticationSchemeOptions>
    {
        public TestAuthentication(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder)
            : base(options, logger, encoder)
        {
        }

        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            string role = Request.Headers["TestRole"].ToString();
            if (string.IsNullOrEmpty(role))
            {
                return Task.FromResult(AuthenticateResult.NoResult());
            }

            ClaimsIdentity identity = new ClaimsIdentity(new[]
            {
                new Claim("sub", "8d01ec19-1174-4915-a82e-ff226f80c8e0"),
                new Claim(ClaimTypes.Role, role)
            }, "Test");
            return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), "Test")));
        }
    }

    private sealed class Ownership : IOrderOwnershipPort, IRepairOwnershipPort
    {
        private readonly bool _isOwner;
        private readonly Guid? _ownedRef;
        public Ownership(bool isOwner, Guid? ownedRef = null)
        {
            _isOwner = isOwner;
            _ownedRef = ownedRef;
        }
        public Task<bool> IsOwnedByCustomerAsync(Guid refId, Guid customerId, CancellationToken cancellationToken = default)
        {
            return Task.FromResult(_isOwner && (!_ownedRef.HasValue || _ownedRef.Value == refId));
        }
    }

    private sealed class Repository : IPaymentRepository
    {
        internal static readonly Payment Payment = new Payment(PaymentType.ORDER, Guid.NewGuid(), Guid.NewGuid(), 100_000);
        private readonly List<Payment> _items;
        public Repository() : this(new List<Payment> { Payment })
        {
        }
        public Repository(List<Payment> items)
        {
            _items = items;
        }
        public Task AddAsync(Payment payment, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task<Payment?> GetByIdForUpdateAsync(Guid id, CancellationToken cancellationToken = default) => GetByIdAsync(id, cancellationToken);
        public Task UpdateAsync(Payment payment, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task<Payment?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) => Task.FromResult<Payment?>(id == Payment.Id ? Payment : null);
        public Task<List<Payment>> GetAllAsync(CancellationToken cancellationToken = default) => Task.FromResult(_items);
        public Task<List<Payment>> GetByRefIdAsync(Guid refId, PaymentType type, CancellationToken cancellationToken = default)
            => Task.FromResult(_items.Where(payment => payment.Type == type && (payment.OrderId ?? payment.RepairRequestId) == refId).ToList());
        public Task<(List<Payment> Items, int TotalCount)> GetPageAsync(int pageNumber, int pageSize, PaymentType? type,
            TransactionStatus? status, Guid? refId, CancellationToken cancellationToken = default)
        {
            List<Payment> rows = _items.Where(payment => (!type.HasValue || payment.Type == type)
                && (!status.HasValue || payment.Status == status)
                && (!refId.HasValue || (payment.OrderId ?? payment.RepairRequestId) == refId)).ToList();
            return Task.FromResult((rows.OrderByDescending(payment => payment.CreatedAt).ThenBy(payment => payment.Id)
                .Skip((pageNumber - 1) * pageSize).Take(pageSize).ToList(), rows.Count));
        }
    }
    private sealed class Refunds : IRefundManagementService
    {
        public Task<RefundPage> GetPageAsync(int page, int size, Guid? orderId, string? status, CancellationToken ct)
        {
            return Task.FromResult(new RefundPage(new List<RefundDetails>(), 0, page, size));
        }
        public Task<RefundDetails> ConfirmAsync(Guid id, Guid actor, string reference, CancellationToken ct)
        {
            Assert.Equal(Guid.Parse("8d01ec19-1174-4915-a82e-ff226f80c8e0"), actor);
            return Task.FromResult(new RefundDetails(id, Guid.NewGuid(), null, "ORDER_CANCELATION", "SUCCESS", 100000,
                reference, actor, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow));
        }
    }
    private sealed class ReturnCreation : IReturnRefundCreation
    {
        public Task<ReturnRefundCreationResult> EnsureAsync(Guid ticketId, CancellationToken cancellationToken = default)
        {
            return Task.FromResult(new ReturnRefundCreationResult(ticketId, Guid.NewGuid(), Guid.NewGuid(), 100000, "PENDING", true));
        }
    }
}
