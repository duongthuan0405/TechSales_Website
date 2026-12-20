using CommonModule.BusinessExceptions;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Logging.Abstractions;
using PaymentRefundModule.Application.Ports;
using PaymentRefundModule.Application.Repositories;
using PaymentRefundModule.Application.Services;
using PaymentRefundModule.Application.Services.Payments;
using PaymentRefundModule.Application.UseCases.ProcessPaymentNotification;
using PaymentRefundModule.Domain.Entities;
using PaymentRefundModule.Domain.Enums;
using PaymentRefundModule.Infrastructure.Persistence;
using PaymentRefundModule.Infrastructure.Persistence.Models;
using PaymentRefundModule.Infrastructure.Repositories;
using PaymentRefundModule.Infrastructure.Services;
using Xunit;

namespace PaymentRefundModule.Tests;

public sealed class CancellationRefundTests
{
    [Fact]
    public async Task Verified_callback_after_local_cancellation_keeps_real_payment_success_and_schedules_refund()
    {
        await using Fixture fixture = await Fixture.Create();
        await fixture.AddPayment(TransactionStatus.CANCELLED, TransactionMethodType.ONLINE, 500000);
        Guid paymentId = (await fixture.Db.Payments.SingleAsync()).Id;
        ProcessPaymentNotification_UCHandler handler = new ProcessPaymentNotification_UCHandler(
            new SqliteRepository(fixture.Db), new ExecuteAtomically(fixture.Db, NullLogger<ExecuteAtomically>.Instance),
            NullLogger<ProcessPaymentNotification_UCHandler>.Instance, fixture);
        await handler.Handle(new ProcessPaymentNotification_UCInput(paymentId, 500000, "VNPAY", "LATE-1",
            PaymentNotificationStatus.Success), default);
        await fixture.Reconcile();
        Assert.Equal(TransactionStatus.SUCCESS, (await fixture.Db.Payments.SingleAsync()).Status);
        Assert.Equal(500000, Assert.Single(await fixture.Db.Refunds.ToListAsync()).Amount);
    }

    [Fact]
    public async Task Paid_cancellation_creates_one_pending_refund_and_retry_does_not_duplicate()
    {
        await using Fixture fixture = await Fixture.Create();
        await fixture.AddPayment(TransactionStatus.SUCCESS, TransactionMethodType.ONLINE, 500000);
        await fixture.Reconcile();
        await fixture.Reconcile();
        RefundDbModel refund = Assert.Single(await fixture.Db.Refunds.ToListAsync());
        Assert.Equal(500000, refund.Amount);
        Assert.Equal(RefundType.ORDER_CANCELATION, refund.Type);
        Assert.Equal(TransactionStatus.PENDING, refund.Status);
        Assert.Null(refund.ReturnTicketId);
        Assert.Null(refund.CompletedAt);
        Assert.Equal(TransactionStatus.SUCCESS, (await fixture.Db.Payments.SingleAsync()).Status);
    }

    [Fact]
    public async Task Unpaid_cash_is_cancelled_without_refund()
    {
        await using Fixture fixture = await Fixture.Create();
        await fixture.AddPayment(TransactionStatus.PENDING, TransactionMethodType.CASH, 500000);
        await fixture.Reconcile();
        Assert.Equal(TransactionStatus.CANCELLED, (await fixture.Db.Payments.SingleAsync()).Status);
        Assert.Empty(await fixture.Db.Refunds.ToListAsync());
    }

    [Fact]
    public async Task Active_order_is_not_changed()
    {
        await using Fixture fixture = await Fixture.Create();
        fixture.Cancelled = false;
        await fixture.AddPayment(TransactionStatus.SUCCESS, TransactionMethodType.ONLINE, 500000);
        await fixture.Reconcile();
        Assert.Empty(await fixture.Db.Refunds.ToListAsync());
    }

    [Fact]
    public async Task Existing_successful_and_pending_refunds_reserve_capacity()
    {
        await using Fixture fixture = await Fixture.Create();
        await fixture.AddPayment(TransactionStatus.SUCCESS, TransactionMethodType.ONLINE, 500000);
        fixture.AddRefund(100000, TransactionStatus.SUCCESS);
        fixture.AddRefund(150000, TransactionStatus.PENDING);
        fixture.AddRefund(900000, TransactionStatus.FAILED);
        await fixture.Db.SaveChangesAsync();
        await fixture.Reconcile();
        Assert.Contains(await fixture.Db.Refunds.ToListAsync(), row => row.Amount == 250000 && row.Status == TransactionStatus.PENDING);
    }

    [Theory]
    [InlineData((int)GatewayPaymentStatus.Pending)]
    [InlineData((int)GatewayPaymentStatus.Unknown)]
    public async Task Live_or_unknown_online_payment_is_cancelled_locally_without_refund(int result)
    {
        await using Fixture fixture = await Fixture.Create();
        fixture.GatewayStatus = (GatewayPaymentStatus)result;
        await fixture.AddPayment(TransactionStatus.PENDING, TransactionMethodType.ONLINE, 500000, "https://gateway.test/pay");
        await fixture.Reconcile();
        Assert.Equal(TransactionStatus.CANCELLED, (await fixture.Db.Payments.SingleAsync()).Status);
        Assert.Empty(await fixture.Db.Refunds.ToListAsync());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("https://gateway.test/pay")]
    public async Task Unpaid_online_is_cancelled_even_when_gateway_is_unavailable(string? url)
    {
        await using Fixture fixture = await Fixture.Create();
        fixture.GatewayThrows = true;
        await fixture.AddPayment(TransactionStatus.PENDING, TransactionMethodType.ONLINE, 500000, url);
        await fixture.Reconcile();
        await fixture.Reconcile();
        Assert.Equal(TransactionStatus.CANCELLED, (await fixture.Db.Payments.AsNoTracking().SingleAsync()).Status);
        Assert.Empty(await fixture.Db.Refunds.ToListAsync());
    }

    [Fact]
    public async Task Cancellation_is_committed_before_query_and_a_later_receipt_is_refunded_once()
    {
        await using Fixture fixture = await Fixture.Create();
        await fixture.AddPayment(TransactionStatus.PENDING, TransactionMethodType.ONLINE, 500000, "https://gateway.test/pay");
        fixture.DuringQuery = async payment =>
        {
            Assert.Equal(TransactionStatus.CANCELLED, payment.Status);
            Assert.Equal(TransactionStatus.CANCELLED,
                (await fixture.Db.Payments.AsNoTracking().SingleAsync()).Status);
            // A separate transaction can see the committed cancellation during the gateway call.
            await using var other = new PaymentRefundDbContext(new DbContextOptionsBuilder<PaymentRefundDbContext>()
                .UseSqlite(fixture.ConnectionString).ReplaceService<IModelCustomizer, SqliteModelCustomizer>().Options);
            Assert.Equal(TransactionStatus.CANCELLED,
                (await other.Payments.AsNoTracking().SingleAsync()).Status);
        };
        await fixture.Reconcile();
        fixture.DuringQuery = null;
        fixture.GatewayStatus = GatewayPaymentStatus.Success;
        await fixture.Reconcile();
        await fixture.Reconcile();
        Assert.Equal(TransactionStatus.SUCCESS, (await fixture.Db.Payments.AsNoTracking().SingleAsync()).Status);
        Assert.Equal(500000, Assert.Single(await fixture.Db.Refunds.ToListAsync()).Amount);
    }

    [Theory]
    [InlineData(TransactionStatus.PENDING)]
    [InlineData(TransactionStatus.FAILED)]
    [InlineData(TransactionStatus.CANCELLED)]
    public async Task Verified_late_success_is_recorded_and_refunded(TransactionStatus initial)
    {
        await using Fixture fixture = await Fixture.Create();
        fixture.GatewayStatus = GatewayPaymentStatus.Success;
        await fixture.AddPayment(initial, TransactionMethodType.ONLINE, 500000, "https://gateway.test/pay");
        await fixture.Reconcile();
        await fixture.Reconcile();
        Assert.Equal(TransactionStatus.SUCCESS, (await fixture.Db.Payments.SingleAsync()).Status);
        Assert.Equal(500000, Assert.Single(await fixture.Db.Refunds.ToListAsync()).Amount);
    }

    [Fact]
    public async Task Gateway_error_does_not_hide_already_collected_money()
    {
        await using Fixture fixture = await Fixture.Create();
        fixture.GatewayThrows = true;
        await fixture.AddPayment(TransactionStatus.SUCCESS, TransactionMethodType.ONLINE, 500000);
        await fixture.AddPayment(TransactionStatus.PENDING, TransactionMethodType.ONLINE, 500000, "https://gateway.test/pay");
        await fixture.Reconcile();
        Assert.Equal(500000, Assert.Single(await fixture.Db.Refunds.ToListAsync()).Amount);
    }

    [Fact]
    public async Task Manual_confirmation_records_receipt_actor_and_is_idempotent()
    {
        await using Fixture fixture = await Fixture.Create();
        await fixture.AddPayment(TransactionStatus.SUCCESS, TransactionMethodType.ONLINE, 500000);
        await fixture.Reconcile();
        Guid id = (await fixture.Db.Refunds.SingleAsync()).Id;
        Guid actor = Guid.NewGuid();
        RefundManagementService service = fixture.Management();
        var first = await service.ConfirmAsync(id, actor, " BANK-001 ", default);
        var second = await service.ConfirmAsync(id, Guid.NewGuid(), "BANK-001", default);
        Assert.Equal("SUCCESS", first.Status);
        Assert.True(first.ConfirmedNow);
        Assert.False(second.ConfirmedNow);
        Assert.Equal(actor, second.ConfirmedBy);
        Assert.Equal(first.CompletedAt, second.CompletedAt);
        await Assert.ThrowsAsync<BusinessException>(() => service.ConfirmAsync(id, actor, "BANK-002", default));
        await fixture.Reconcile();
        Assert.Single(await fixture.Db.Refunds.ToListAsync());
    }

    [Fact]
    public async Task Over_refund_confirmation_is_rejected()
    {
        await using Fixture fixture = await Fixture.Create();
        await fixture.AddPayment(TransactionStatus.SUCCESS, TransactionMethodType.ONLINE, 100000);
        RefundDbModel refund = fixture.AddRefund(200000, TransactionStatus.PENDING);
        await fixture.Db.SaveChangesAsync();
        await Assert.ThrowsAsync<BusinessException>(() => fixture.Management().ConfirmAsync(refund.Id, Guid.NewGuid(), "R1", default));
        Assert.Equal(TransactionStatus.PENDING, (await fixture.Db.Refunds.SingleAsync()).Status);
    }

    internal sealed class Fixture : IAsyncDisposable, IOrderOwnershipPort, IRepairOwnershipPort, IPaymentAmountPort, IReturnRefundSource, ICancelledOrderQuery, IPaymentLockService, IPaymentGatewayFactory, IPaymentGatewayStrategy
    {
        private readonly SqliteConnection _connection;
        public PaymentRefundDbContext Db { get; }
        public Guid OrderId { get; } = Guid.NewGuid();
        public ReturnRefundSource? ReturnSource { get; set; }
        public bool Cancelled { get; set; } = true;
        public bool GatewayThrows { get; set; }
        public Func<Payment, Task>? DuringQuery { get; set; }
        public string ConnectionString => _connection.ConnectionString;
        public GatewayPaymentStatus GatewayStatus { get; set; } = GatewayPaymentStatus.Pending;
        public string GatewayCode => "VNPAY";
        private Fixture(SqliteConnection connection, PaymentRefundDbContext db)
        {
            _connection = connection;
            Db = db;
        }
        public static async Task<Fixture> Create()
        {
            SqliteConnection connection = new SqliteConnection($"Data Source=cancel-{Guid.NewGuid():N};Mode=Memory;Cache=Shared");
            await connection.OpenAsync();
            PaymentRefundDbContext db = new PaymentRefundDbContext(new DbContextOptionsBuilder<PaymentRefundDbContext>().UseSqlite(connection).ReplaceService<IModelCustomizer, SqliteModelCustomizer>().Options);
            await db.Database.EnsureCreatedAsync();
            return new Fixture(connection, db);
        }
        public async Task AddPayment(TransactionStatus status, TransactionMethodType type, long amount, string? url = null)
        {
            TransactionMethodDbModel? existing = await Db.TransactionMethods.FirstOrDefaultAsync(row => row.Type == type);
            Guid method = existing?.Id ?? Guid.NewGuid();
            if (existing == null)
            {
                Db.TransactionMethods.Add(new TransactionMethodDbModel
                {
                    Id = method, Name = type.ToString(), Code = type == TransactionMethodType.CASH ? "CASH" : "VNPAY", Type = type
                });
            }
            DateTimeOffset now = DateTimeOffset.UtcNow;
            Db.Payments.Add(new PaymentDbModel
            {
                Id = Guid.NewGuid(), Type = PaymentType.ORDER, OrderId = OrderId, TransactionMethodId = method,
                Status = status, Amount = amount, PaymentUrl = url, CreatedAt = now, UpdatedAt = now,
                CompletedAt = status == TransactionStatus.SUCCESS ? now : null
            });
            await Db.SaveChangesAsync();
        }
        public RefundDbModel AddRefund(long amount, TransactionStatus status)
        {
            RefundDbModel refund = new RefundDbModel
            {
                Id = Guid.NewGuid(), OrderId = OrderId, Type = RefundType.ORDER_CANCELATION, Amount = amount,
                Status = status, CreatedAt = DateTimeOffset.UtcNow, UpdatedAt = DateTimeOffset.UtcNow
            };
            Db.Refunds.Add(refund);
            return refund;
        }
        public Task Reconcile()
        {
            return new OrderCancellationPayments(Db, this, new SqliteRepository(Db), this, this,
                new ExecuteAtomically(Db, NullLogger<ExecuteAtomically>.Instance), NullLogger<OrderCancellationPayments>.Instance)
                .ReconcileAsync(OrderId);
        }
        public PaymentCreationService PaymentCreation()
        {
            return new PaymentCreationService(new SqliteRepository(Db), new TransactionMethodRepository(Db),
                new PaymentOwnershipService(this, this), this,
                new ExecuteAtomically(Db, NullLogger<ExecuteAtomically>.Instance), this, this);
        }
        public Task<bool> IsOwnedByCustomerAsync(Guid id, Guid customerId, CancellationToken cancellationToken = default)
        {
            return Task.FromResult(true);
        }
        public Task<long> GetAmountAsync(PaymentType type, Guid id, CancellationToken cancellationToken = default)
        {
            return Task.FromResult(500000L);
        }
        public ReturnRefundCreation ReturnCreation()
        {
            return new ReturnRefundCreation(Db, this, this, new ExecuteAtomically(Db, NullLogger<ExecuteAtomically>.Instance));
        }
        public Task<ReturnRefundSource?> GetAsync(Guid ticketId, CancellationToken cancellationToken = default)
        {
            ReturnRefundSource? result = ReturnSource;
            if (result != null && result.TicketId != ticketId)
            {
                result = null;
            }
            return Task.FromResult(result);
        }
        public Task<List<Guid>> GetCandidateIdsAsync(int offset, int limit, CancellationToken cancellationToken = default)
        {
            List<Guid> ids = new List<Guid>();
            if (ReturnSource != null && offset == 0)
            {
                ids.Add(ReturnSource.TicketId);
            }
            return Task.FromResult(ids);
        }
        public RefundManagementService Management()
        {
            return new RefundManagementService(Db, this, new ExecuteAtomically(Db, NullLogger<ExecuteAtomically>.Instance), this);
        }
        public Task<bool> IsCancelledAsync(Guid id, CancellationToken cancellationToken = default) => Task.FromResult(Cancelled);
        public Task LockReferenceAsync(PaymentType type, Guid id, CancellationToken cancellationToken = default)
        {
            Assert.NotNull(Db.Database.CurrentTransaction);
            return Task.CompletedTask;
        }
        public Task<bool> TryLockReferenceAsync(PaymentType type, Guid id, CancellationToken cancellationToken = default) => Task.FromResult(true);
        public Task<IPaymentGatewayStrategy> GetStrategyAsync(Guid id, CancellationToken cancellationToken = default) => Task.FromResult<IPaymentGatewayStrategy>(this);
        public async Task<GatewayPaymentResult> QueryAsync(Payment payment, CancellationToken cancellationToken = default)
        {
            if (DuringQuery != null)
            {
                await DuringQuery(payment);
            }
            if (GatewayThrows)
            {
                throw new HttpRequestException("Test gateway unavailable");
            }
            return new GatewayPaymentResult(GatewayStatus, "TXN-1");
        }
        public Task<PaymentCheckoutResult> CheckoutAsync(PaymentCheckoutRequest request, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public async ValueTask DisposeAsync()
        {
            await Db.DisposeAsync();
            await _connection.DisposeAsync();
        }
    }

    [Fact]
    public async Task Replacement_query_success_is_committed_in_actual_database_despite_http_conflict()
    {
        await using Fixture fixture = await Fixture.Create();
        fixture.GatewayStatus = GatewayPaymentStatus.Success;
        await fixture.AddPayment(TransactionStatus.PENDING, TransactionMethodType.ONLINE, 500000, "https://gateway.test/pay");
        Guid methodId = Guid.NewGuid();
        fixture.Db.TransactionMethods.Add(new TransactionMethodDbModel { Id = methodId, Name = "Cash", Code = "CASH", Type = TransactionMethodType.CASH });
        await fixture.Db.SaveChangesAsync();
        await Assert.ThrowsAsync<BusinessException>(() => fixture.PaymentCreation().ExecuteAsync(Guid.NewGuid(), "ORDER", fixture.OrderId, methodId, true, default));
        fixture.Db.ChangeTracker.Clear();
        PaymentDbModel persisted = Assert.Single(await fixture.Db.Payments.AsNoTracking().ToListAsync());
        Assert.Equal(TransactionStatus.SUCCESS, persisted.Status);
        Assert.Equal("TXN-1", persisted.TransactionRef);
        Assert.NotNull(persisted.CompletedAt);
    }

    private sealed class SqliteModelCustomizer : ModelCustomizer
    {
        public SqliteModelCustomizer(ModelCustomizerDependencies dependencies) : base(dependencies) { }
        public override void Customize(ModelBuilder builder, DbContext context)
        {
            base.Customize(builder, context);
            builder.Entity<PaymentDbModel>().Property(row => row.CreatedAt)
                .HasConversion(value => value.UtcTicks, value => new DateTimeOffset(value, TimeSpan.Zero)).HasColumnType("INTEGER");
            builder.Entity<RefundDbModel>().Property(row => row.CreatedAt)
                .HasConversion(value => value.UtcTicks, value => new DateTimeOffset(value, TimeSpan.Zero)).HasColumnType("INTEGER");
        }
    }

    private sealed class SqliteRepository : IPaymentRepository
    {
        private readonly PaymentRefundDbContext _db;
        private readonly PaymentRepository _inner;
        public SqliteRepository(PaymentRefundDbContext db)
        {
            _db = db;
            _inner = new PaymentRepository(db);
        }
        public Task<Payment?> GetByIdForUpdateAsync(Guid id, CancellationToken ct = default)
        {
            Assert.NotNull(_db.Database.CurrentTransaction);
            return _inner.GetByIdAsync(id, ct);
        }
        public Task AddAsync(Payment p, CancellationToken ct = default) => _inner.AddAsync(p, ct);
        public Task UpdateAsync(Payment p, CancellationToken ct = default) => _inner.UpdateAsync(p, ct);
        public Task<Payment?> GetByIdAsync(Guid id, CancellationToken ct = default) => _inner.GetByIdAsync(id, ct);
        public Task<List<Payment>> GetAllAsync(CancellationToken ct = default) => _inner.GetAllAsync(ct);
        public Task<(List<Payment> Items, int TotalCount)> GetPageAsync(int page, int size, PaymentType? type, TransactionStatus? status, Guid? id, CancellationToken ct = default) => _inner.GetPageAsync(page, size, type, status, id, ct);
        public Task<List<Payment>> GetByRefIdAsync(Guid id, PaymentType type, CancellationToken ct = default) => _inner.GetByRefIdAsync(id, type, ct);
    }
}
