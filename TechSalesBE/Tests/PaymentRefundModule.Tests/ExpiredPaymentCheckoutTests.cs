using CommonModule.BusinessExceptions;
using PaymentRefundModule.Application.Exceptions;
using PaymentRefundModule.Application.Ports;
using PaymentRefundModule.Application.Repositories;
using PaymentRefundModule.Application.Services;
using PaymentRefundModule.Application.Services.Payments;
using PaymentRefundModule.Application.UseCases.CheckoutPayment;
using PaymentRefundModule.Domain.Entities;
using PaymentRefundModule.Domain.Enums;
using Xunit;

namespace PaymentRefundModule.Tests;

public sealed class ExpiredPaymentCheckoutTests
{
    [Fact]
    public async Task Reopening_a_verified_live_link_does_not_require_status_query_or_create_a_new_payment()
    {
        Fixture fixture = new Fixture("VNPAY", GatewayPaymentStatus.Unknown)
        {
            ReusableUrl = true,
            QueryError = new HttpRequestException("Query unavailable")
        };
        CheckoutPayment_UCOutput first = await fixture.Checkout();
        CheckoutPayment_UCOutput second = await fixture.Checkout();
        Assert.Equal(fixture.Original.Id, first.PaymentId);
        Assert.Equal(fixture.Original.PaymentUrl, first.PaymentUrl);
        Assert.Equal(first, second);
        Assert.Equal(0, fixture.QueryCalls);
        Assert.Equal(0, fixture.CheckoutCalls);
        Assert.Single(fixture.Rows);
        Assert.Equal(TransactionStatus.PENDING, fixture.Original.Status);
    }
    [Theory]
    [InlineData("VNPAY", (int)GatewayPaymentStatus.Failed)]
    public async Task VerifiedTerminalSessionCreatesNewPaymentAndReturnsItsUrl(string gateway, int status)
    {
        Fixture fixture = new Fixture(gateway, (GatewayPaymentStatus)status);
        CheckoutPayment_UCOutput result = await fixture.Checkout();

        Assert.Equal(TransactionStatus.FAILED, fixture.Original.Status);
        Assert.NotEqual(fixture.Original.Id, result.PaymentId);
        Payment replacement = Assert.Single(fixture.Rows, item => item.Status == TransactionStatus.PENDING);
        Assert.Equal(replacement.Id, result.PaymentId);
        Assert.Equal(fixture.Original.OrderId, replacement.OrderId);
        Assert.Equal(fixture.Original.TransactionMethodId, replacement.TransactionMethodId);
        Assert.Equal(12000, replacement.Amount); // Reload the payable amount, not the old 10000 snapshot.
        Assert.Equal("https://gateway.example/new", result.PaymentUrl);
        Assert.True(fixture.CommitsAtGateway > 0); // Replacement committed before external create.

        CheckoutPayment_UCOutput retry = await fixture.Checkout();
        Assert.Equal(result, retry);
        Assert.Equal(2, fixture.Rows.Count);
        Assert.Equal(1, fixture.CheckoutCalls);
    }

    [Theory]
    [InlineData((int)GatewayPaymentStatus.Unknown)]
    public async Task UnknownGatewayResultCannotFinalizeOrReplace(int status)
    {
        Fixture fixture = new Fixture("VNPAY", (GatewayPaymentStatus)status);
        BusinessException error = await Assert.ThrowsAsync<BusinessException>(() => fixture.Checkout());
        Assert.Equal(BusinessExceptionCode.CONFLICT, error.Code);
        Assert.Equal(TransactionStatus.PENDING, fixture.Original.Status);
        Assert.Single(fixture.Rows);
        Assert.Equal(0, fixture.CheckoutCalls);
    }

    [Fact]
    public async Task EveryCheckoutQueriesStoredUrlAndReusesItOnlyWhenGatewayIsStillPending()
    {
        Fixture fixture = new Fixture("VNPAY", GatewayPaymentStatus.Pending);
        CheckoutPayment_UCOutput first = await fixture.Checkout();
        CheckoutPayment_UCOutput second = await fixture.Checkout();
        Assert.Equal(fixture.Original.Id, first.PaymentId);
        Assert.Equal(fixture.Original.PaymentUrl, first.PaymentUrl);
        Assert.Equal(first, second);
        Assert.Equal(2, fixture.QueryCalls);
        Assert.Equal(0, fixture.CheckoutCalls);
        Assert.Single(fixture.Rows);
        Assert.Equal(TransactionStatus.PENDING, fixture.Original.Status);
    }

    [Fact]
    public async Task ConfirmedSuccessIsCommittedWithoutCreatingAnotherPayment()
    {
        Fixture fixture = new Fixture("VNPAY", GatewayPaymentStatus.Success);
        BusinessException error = await Assert.ThrowsAsync<BusinessException>(() => fixture.Checkout());
        Assert.Equal(BusinessExceptionMessage.PaymentAlreadyPaid, error.Message);
        Assert.Equal(TransactionStatus.SUCCESS, fixture.Original.Status);
        Assert.Equal("123456", fixture.Original.TransactionRef);
        Assert.Equal(1, fixture.Commits);
        Assert.Single(fixture.Rows);
        Assert.Equal(0, fixture.CheckoutCalls);
    }

    [Fact]
    public async Task CallbackDuringQueryWinsOverExpiredQueryResult()
    {
        Fixture fixture = new Fixture("VNPAY", GatewayPaymentStatus.Failed);
        fixture.DuringQuery = () => fixture.Original.ConfirmOnline("ipn-success");
        await Assert.ThrowsAsync<BusinessException>(() => fixture.Checkout());
        Assert.Equal(TransactionStatus.SUCCESS, fixture.Original.Status);
        Assert.Single(fixture.Rows);
        Assert.Equal(0, fixture.CheckoutCalls);
    }

    [Fact]
    public async Task GatewayTimeoutKeepsOldPendingAndDoesNotIssueNewUrl()
    {
        Fixture fixture = new Fixture("VNPAY", GatewayPaymentStatus.Failed);
        fixture.QueryError = new HttpRequestException("query unavailable");
        await Assert.ThrowsAsync<BusinessException>(() => fixture.Checkout());
        Assert.Equal(TransactionStatus.PENDING, fixture.Original.Status);
        Assert.Single(fixture.Rows);
        Assert.Equal(0, fixture.CheckoutCalls);
    }

    [Fact]
    public async Task FailedNewCheckoutRetainsReplacementAndRetryReusesItsId()
    {
        Fixture fixture = new Fixture("VNPAY", GatewayPaymentStatus.Failed);
        fixture.FailCreate = true;
        await Assert.ThrowsAsync<BusinessException>(() => fixture.Checkout());
        Assert.Equal(TransactionStatus.FAILED, fixture.Original.Status);
        Payment replacement = Assert.Single(fixture.Rows, item => item.Status == TransactionStatus.PENDING);
        Assert.Null(replacement.PaymentUrl);
        fixture.FailCreate = false;
        CheckoutPayment_UCOutput result = await fixture.Checkout();
        Assert.Equal(replacement.Id, result.PaymentId);
        Assert.Equal(2, fixture.Rows.Count);
    }

    [Fact]
    public async Task StoredUrlIsQueriedInsteadOfReturnedBlindly()
    {
        Fixture fixture = new Fixture("VNPAY", GatewayPaymentStatus.Failed);
        fixture.Original.SetPaymentUrl("https://gateway.example/legacy");
        CheckoutPayment_UCOutput result = await fixture.Checkout();
        Assert.NotEqual(fixture.Original.Id, result.PaymentId);
        Assert.Equal(1, fixture.QueryCalls);
    }

    [Fact]
    public async Task MultiplePendingPaymentsAreNotPickedArbitrarily()
    {
        Fixture fixture = new Fixture("VNPAY", GatewayPaymentStatus.Failed);
        fixture.Rows.Add(new Payment(PaymentType.ORDER, fixture.Original.OrderId!.Value,
            fixture.Original.TransactionMethodId, 10000, fixture.Original.TransactionMethod));
        BusinessException error = await Assert.ThrowsAsync<BusinessException>(() => fixture.Checkout());
        Assert.Equal(BusinessExceptionMessage.MultiplePendingPayments, error.Message);
        Assert.Equal(0, fixture.QueryCalls);
        Assert.Equal(0, fixture.CheckoutCalls);
    }

    private sealed class Fixture : IPaymentRepository, IPaymentAmountPort,
        IPaymentGatewayFactory, IPaymentGatewayStrategy, IExecuteAtomically, IPaymentLockService,
        IOrderOwnershipPort, IRepairOwnershipPort
    {
        private GatewayPaymentStatus _queryStatus;
        public Payment Original { get; }
        public List<Payment> Rows { get; } = new List<Payment>();
        public int Commits { get; private set; }
        public int CommitsAtGateway { get; private set; }
        public int QueryCalls { get; private set; }
        public int CheckoutCalls { get; private set; }
        public Action? DuringQuery { get; set; }
        public Exception? QueryError { get; set; }
        public bool FailCreate { get; set; }
        public bool ReusableUrl { get; set; }
        public bool CanReuseCheckoutUrl(Payment payment, DateTimeOffset now) => ReusableUrl;
        public string GatewayCode => "TEST";

        public Fixture(string gateway, GatewayPaymentStatus queryStatus)
        {
            _queryStatus = queryStatus;
            Guid methodId = Guid.NewGuid();
            Original = new Payment(PaymentType.ORDER, Guid.NewGuid(), methodId, 10000,
                new TransactionMethod(methodId, gateway, TransactionMethodType.ONLINE, gateway));
            Original.SetPaymentUrl("https://gateway.example/expired");
            Rows.Add(Original);
        }

        public Task<CheckoutPayment_UCOutput> Checkout()
        {
            CheckoutPayment_UCHandler handler = new CheckoutPayment_UCHandler(new PaymentCheckoutService(this,
                new PaymentOwnershipService(this, this), this, this, this, this));
            return handler.Handle(new CheckoutPayment_UCInput(Guid.NewGuid(), Original.Id), default);
        }

        public Task<Payment?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
        {
            return Task.FromResult(Rows.SingleOrDefault(item => item.Id == id));
        }
        public Task<Payment?> GetByIdForUpdateAsync(Guid id, CancellationToken cancellationToken = default)
        {
            return GetByIdAsync(id, cancellationToken);
        }
        public Task<List<Payment>> GetByRefIdAsync(Guid refId, PaymentType type, CancellationToken cancellationToken = default)
        {
            return Task.FromResult(Rows.Where(item => item.OrderId == refId && item.Type == type).ToList());
        }
        public Task UpdateAsync(Payment payment, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task AddAsync(Payment payment, CancellationToken cancellationToken = default)
        {
            Rows.Add(payment);
            return Task.CompletedTask;
        }
        public Task<List<Payment>> GetAllAsync(CancellationToken cancellationToken = default) => Task.FromResult(Rows.ToList());
        public Task<(List<Payment> Items, int TotalCount)> GetPageAsync(int pageNumber, int pageSize,
            PaymentType? type, TransactionStatus? status, Guid? refId, CancellationToken cancellationToken = default)
        {
            throw new NotSupportedException();
        }
        public Task<GatewayPaymentResult> QueryAsync(Payment payment, CancellationToken cancellationToken)
        {
            QueryCalls++;
            if (QueryError != null)
            {
                throw QueryError;
            }
            DuringQuery?.Invoke();
            GatewayPaymentResult result = new GatewayPaymentResult(_queryStatus, "123456");
            _queryStatus = GatewayPaymentStatus.Pending;
            return Task.FromResult(result);
        }
        public Task<long> GetAmountAsync(PaymentType type, Guid refId, CancellationToken cancellationToken = default)
        {
            return Task.FromResult(12000L);
        }
        public Task<IPaymentGatewayStrategy> GetStrategyAsync(Guid transactionMethodId, CancellationToken cancellationToken = default)
        {
            return Task.FromResult<IPaymentGatewayStrategy>(this);
        }
        public Task<PaymentCheckoutResult> CheckoutAsync(PaymentCheckoutRequest request, CancellationToken cancellationToken = default)
        {
            CheckoutCalls++;
            CommitsAtGateway = Commits;
            if (FailCreate)
            {
                throw new BusinessException(BusinessExceptionCode.CONFLICT, "Gateway unavailable");
            }
            return Task.FromResult(new PaymentCheckoutResult("https://gateway.example/new", DateTimeOffset.UtcNow.AddMinutes(15)));
        }
        public async Task<T> ExecuteAtomicallyAsync<T>(Func<Task<T>> mainTask, CancellationToken cancellationToken = default)
        {
            T result = await mainTask();
            Commits++;
            return result;
        }
        public Task<bool> TryLockReferenceAsync(PaymentType type, Guid refId, CancellationToken cancellationToken = default) => Task.FromResult(true);
        public Task LockReferenceAsync(PaymentType type, Guid refId, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task<bool> IsOwnedByCustomerAsync(Guid refId, Guid customerId, CancellationToken cancellationToken = default) => Task.FromResult(true);
    }
}
