using PaymentRefundModule.Application.Services.Payments;
using CommonModule.Application.Behaviors;
using CommonModule.BusinessExceptions;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using PaymentRefundModule.Application.Ports;
using PaymentRefundModule.Application.Repositories;
using PaymentRefundModule.Application.Services;
using PaymentRefundModule.Presentation.Contracts.CreatePayment;
using PaymentRefundModule.Presentation.Contracts.ReplacePayment;
using PaymentRefundModule.Domain.Entities;
using PaymentRefundModule.Domain.Enums;
using Xunit;

namespace PaymentRefundModule.Tests;

public sealed class PaymentContractTests
{
    [Fact]
    public async Task CreateThenReplaceUsesSameUseCasesAndKeepsOnePending()
    {
        Repository repository = new Repository();
        using ServiceProvider provider = BuildProvider(repository);
        IPaymentCreateContract create = provider.GetRequiredService<IPaymentCreateContract>();
        IPaymentReplaceContract replace = provider.GetRequiredService<IPaymentReplaceContract>();
        Guid customer = Guid.NewGuid();
        Guid reference = Guid.NewGuid();
        CreatePaymentResult first = await create.CreatePaymentAsync(customer, "ORDER", reference, Methods.Cash);
        BusinessException duplicate = await Assert.ThrowsAsync<BusinessException>(() => create.CreatePaymentAsync(customer, "ORDER", reference, Methods.Cash));
        Assert.Equal(BusinessExceptionCode.CONFLICT, duplicate.Code);
        ReplacePaymentResult second = await replace.ReplacePaymentAsync(customer, "order", reference, Methods.Online);
        Assert.Equal(first.PaymentId, second.ReplacedPaymentId);
        Assert.NotEqual(first.PaymentId, second.PaymentId);
        Assert.Equal(TransactionStatus.CANCELLED, repository.Items.Single(item => item.Id == first.PaymentId).Status);
        Assert.Single(repository.Items.Where(item => item.Status == TransactionStatus.PENDING));
        Assert.Equal(100_000, repository.Items.Single(item => item.Id == second.PaymentId).Amount);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Same_pending_method_without_url_is_rejected_without_mutating_payment(bool online)
    {
        Repository repository = new Repository();
        using ServiceProvider provider = BuildProvider(repository);
        Guid method = online ? Methods.Online : Methods.Cash;
        Guid customer = Guid.NewGuid();
        Guid reference = Guid.NewGuid();
        var created = await provider.GetRequiredService<IPaymentCreateContract>().CreatePaymentAsync(customer, "ORDER", reference, method);
        BusinessException error = await Assert.ThrowsAsync<BusinessException>(() => provider.GetRequiredService<IPaymentReplaceContract>()
            .ReplacePaymentAsync(customer, "ORDER", reference, method));
        Assert.Equal(BusinessExceptionCode.CONFLICT, error.Code);
        Assert.Equal(created.PaymentId, Assert.Single(repository.Items).Id);
        Assert.Equal(TransactionStatus.PENDING, repository.Items[0].Status);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task BothContractsValidateSharedInput(bool replace)
    {
        Repository repository = new Repository();
        using ServiceProvider provider = BuildProvider(repository);
        Func<Task> call = async () =>
        {
            if (replace)
            {
                await provider.GetRequiredService<IPaymentReplaceContract>().ReplacePaymentAsync(Guid.Empty, "INVALID", Guid.Empty, Guid.Empty);
            }
            else
            {
                await provider.GetRequiredService<IPaymentCreateContract>().CreatePaymentAsync(Guid.Empty, "INVALID", Guid.Empty, Guid.Empty);
            }
        };
        BusinessException error = await Assert.ThrowsAsync<BusinessException>(call);
        Assert.Equal(BusinessExceptionCode.BAD_REQUEST, error.Code);
        Assert.Empty(repository.Items);
        Assert.Equal(0, repository.LockCount);
    }

    [Fact]
    public async Task PaidReferenceRejectsCreateAndReplace()
    {
        Repository repository = new Repository();
        Payment payment = new Payment(PaymentType.ORDER, Guid.NewGuid(), Methods.Cash, 100_000);
        payment.ConfirmCash(TransactionMethodType.CASH);
        repository.Items.Add(payment);
        using ServiceProvider provider = BuildProvider(repository);
        await Assert.ThrowsAsync<BusinessException>(() => provider.GetRequiredService<IPaymentCreateContract>()
            .CreatePaymentAsync(Guid.NewGuid(), "ORDER", payment.OrderId!.Value, Methods.Cash));
        await Assert.ThrowsAsync<BusinessException>(() => provider.GetRequiredService<IPaymentReplaceContract>()
            .ReplacePaymentAsync(Guid.NewGuid(), "ORDER", payment.OrderId!.Value, Methods.Cash));
        Assert.Single(repository.Items);
        Assert.Equal(TransactionStatus.SUCCESS, payment.Status);
    }

    [Fact]
    public async Task Online_pending_without_issued_url_can_be_replaced()
    {
        Repository repository = new Repository();
        Payment payment = new Payment(PaymentType.ORDER, Guid.NewGuid(), Methods.Online, 100_000);
        repository.Items.Add(payment);
        using ServiceProvider provider = BuildProvider(repository);
        ReplacePaymentResult result = await provider.GetRequiredService<IPaymentReplaceContract>()
            .ReplacePaymentAsync(Guid.NewGuid(), "ORDER", payment.OrderId!.Value, Methods.Cash);
        Assert.Equal(payment.Id, result.ReplacedPaymentId);
        Assert.Equal(TransactionStatus.CANCELLED, payment.Status);
        Assert.Equal(2, repository.Items.Count);
        Assert.Single(repository.Items, item => item.Status == TransactionStatus.PENDING);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RemovedGatewayCannotCreateOrReplacePayment(bool replaceExisting)
    {
        Repository repository = new Repository();
        Guid reference = Guid.NewGuid();
        if (replaceExisting)
        {
            repository.Items.Add(new Payment(PaymentType.ORDER, reference, Methods.Cash, 100_000));
        }
        using ServiceProvider provider = BuildProvider(repository);
        await Assert.ThrowsAsync<BusinessException>(async () =>
        {
            if (replaceExisting)
            {
                await provider.GetRequiredService<IPaymentReplaceContract>().ReplacePaymentAsync(
                    Guid.NewGuid(), "ORDER", reference, Methods.RemovedOnline);
            }
            else
            {
                await provider.GetRequiredService<IPaymentCreateContract>().CreatePaymentAsync(
                    Guid.NewGuid(), "ORDER", reference, Methods.RemovedOnline);
            }
        });
        Assert.Equal(replaceExisting ? 1 : 0, repository.Items.Count);
        Assert.All(repository.Items, payment => Assert.Equal(TransactionStatus.PENDING, payment.Status));
    }

    [Fact]
    public async Task InvalidNewMethodLeavesPreviousPaymentPending()
    {
        Repository repository = new Repository();
        Payment payment = new Payment(PaymentType.REPAIR, Guid.NewGuid(), Methods.Cash, 100_000);
        repository.Items.Add(payment);
        using ServiceProvider provider = BuildProvider(repository);
        await Assert.ThrowsAsync<BusinessException>(() => provider.GetRequiredService<IPaymentReplaceContract>()
            .ReplacePaymentAsync(Guid.NewGuid(), "REPAIR", payment.RepairRequestId!.Value, Guid.NewGuid()));
        Assert.Equal(TransactionStatus.PENDING, payment.Status);
        Assert.Single(repository.Items);
    }

    [Fact]
    public async Task ReplaceWithoutPendingCreatesNewPayment()
    {
        Repository repository = new Repository();
        using ServiceProvider provider = BuildProvider(repository);
        ReplacePaymentResult result = await provider.GetRequiredService<IPaymentReplaceContract>()
            .ReplacePaymentAsync(Guid.NewGuid(), "REPAIR", Guid.NewGuid(), Methods.Cash);
        Assert.Null(result.ReplacedPaymentId);
        Assert.Equal(result.PaymentId, Assert.Single(repository.Items).Id);
    }

    [Theory]
    [InlineData("Pending")]
    [InlineData("Unknown")]
    [InlineData("Error")]
    public async Task Unresolved_online_session_keeps_old_pending_and_does_not_create_replacement(string outcome)
    {
        Repository repository = new Repository();
        Payment payment = OnlinePayment();
        repository.Items.Add(payment);
        Gateway gateway = new Gateway(repository) { Outcome = outcome };
        using ServiceProvider provider = BuildProvider(repository, gateway);
        await Assert.ThrowsAsync<BusinessException>(() => provider.GetRequiredService<IPaymentReplaceContract>()
            .ReplacePaymentAsync(Guid.NewGuid(), "ORDER", payment.OrderId!.Value, Methods.Cash));
        Assert.Equal(TransactionStatus.PENDING, payment.Status);
        Assert.Single(repository.Items);
        Assert.Equal(1, gateway.QueryCount);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Verified_failure_allows_online_to_cash_or_online(bool toOnline)
    {
        Repository repository = new Repository();
        Payment payment = OnlinePayment();
        repository.Items.Add(payment);
        Gateway gateway = new Gateway(repository) { Outcome = "Failed" };
        using ServiceProvider provider = BuildProvider(repository, gateway);
        ReplacePaymentResult result = await provider.GetRequiredService<IPaymentReplaceContract>()
            .ReplacePaymentAsync(Guid.NewGuid(), "ORDER", payment.OrderId!.Value, toOnline ? Methods.Online : Methods.Cash);
        Assert.Equal(payment.Id, result.ReplacedPaymentId);
        Assert.Equal(TransactionStatus.FAILED, payment.Status);
        Assert.Equal(toOnline ? Methods.Online : Methods.Cash,
            Assert.Single(repository.Items, row => row.Status == TransactionStatus.PENDING).TransactionMethodId);
        Assert.Equal(1, gateway.QueryCount);
    }

    [Theory]
    [InlineData("Pending")]
    [InlineData("Unknown")]
    [InlineData("Success")]
    public async Task Same_online_method_with_live_or_unresolved_url_never_creates_replacement(string outcome)
    {
        Repository repository = new Repository();
        Payment payment = OnlinePayment();
        repository.Items.Add(payment);
        Gateway gateway = new Gateway(repository) { Outcome = outcome };
        using ServiceProvider provider = BuildProvider(repository, gateway);
        await Assert.ThrowsAsync<BusinessException>(() => provider.GetRequiredService<IPaymentReplaceContract>()
            .ReplacePaymentAsync(Guid.NewGuid(), "ORDER", payment.OrderId!.Value, Methods.Online));
        Assert.Equal(payment.Id, Assert.Single(repository.Items).Id);
        Assert.Equal(outcome == "Success" ? TransactionStatus.SUCCESS : TransactionStatus.PENDING, payment.Status);
        Assert.Equal(1, gateway.QueryCount);
    }

    [Fact]
    public async Task Query_success_commits_payment_success_before_returning_conflict()
    {
        Repository repository = new Repository();
        Payment payment = OnlinePayment();
        repository.Items.Add(payment);
        Gateway gateway = new Gateway(repository) { Outcome = "Success" };
        using ServiceProvider provider = BuildProvider(repository, gateway);
        await Assert.ThrowsAsync<BusinessException>(() => provider.GetRequiredService<IPaymentReplaceContract>()
            .ReplacePaymentAsync(Guid.NewGuid(), "ORDER", payment.OrderId!.Value, Methods.Cash));
        Assert.Equal(TransactionStatus.SUCCESS, payment.Status);
        Assert.Equal("TXN-ONLINE", payment.TransactionRef);
        Assert.Equal(1, repository.CommitCount);
        Assert.Single(repository.Items);
    }

    [Fact]
    public async Task Callback_during_query_wins_over_failed_query_result()
    {
        Repository repository = new Repository();
        Payment payment = OnlinePayment();
        repository.Items.Add(payment);
        Gateway gateway = new Gateway(repository) { Outcome = "Failed", DuringQuery = () => payment.ConfirmOnline("CALLBACK-1") };
        using ServiceProvider provider = BuildProvider(repository, gateway);
        await Assert.ThrowsAsync<BusinessException>(() => provider.GetRequiredService<IPaymentReplaceContract>()
            .ReplacePaymentAsync(Guid.NewGuid(), "ORDER", payment.OrderId!.Value, Methods.Cash));
        Assert.Equal(TransactionStatus.SUCCESS, payment.Status);
        Assert.Equal("CALLBACK-1", payment.TransactionRef);
        Assert.Single(repository.Items);
    }

    private static Payment OnlinePayment()
    {
        Payment payment = new Payment(PaymentType.ORDER, Guid.NewGuid(), Methods.Online, 100000,
            new TransactionMethod(Methods.Online, "VNPay", TransactionMethodType.ONLINE, "VNPAY"));
        payment.SetPaymentUrl("https://gateway.test/checkout");
        return payment;
    }

    private sealed class Gateway : IPaymentGatewayFactory, IPaymentGatewayStrategy
    {
        private readonly Repository _repository;
        public string Outcome { get; init; } = "Pending";
        public Action? DuringQuery { get; init; }
        public int QueryCount { get; private set; }
        public string GatewayCode => "VNPAY";
        public Gateway(Repository repository)
        {
            _repository = repository;
        }
        public Task<IPaymentGatewayStrategy> GetStrategyAsync(Guid id, CancellationToken cancellationToken = default)
        {
            return Task.FromResult<IPaymentGatewayStrategy>(this);
        }
        public Task<GatewayPaymentResult> QueryAsync(Payment payment, CancellationToken cancellationToken = default)
        {
            Assert.True(_repository.InTransaction);
            Assert.Equal(0, _repository.RowLockCount);
            QueryCount++;
            DuringQuery?.Invoke();
            if (Outcome == "Error")
            {
                throw new HttpRequestException("Gateway unavailable");
            }
            return Task.FromResult(new GatewayPaymentResult(Enum.Parse<GatewayPaymentStatus>(Outcome), "TXN-ONLINE"));
        }
        public Task<PaymentCheckoutResult> CheckoutAsync(PaymentCheckoutRequest request, CancellationToken cancellationToken = default)
        {
            throw new NotSupportedException();
        }
    }

    private static ServiceProvider BuildProvider(Repository repository, Gateway? gateway = null)
    {
        ServiceCollection services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<IPaymentGatewayFactory>(gateway ?? new Gateway(repository));
        services.AddMediatR(options =>
        {
            options.RegisterServicesFromAssembly(typeof(PaymentCreationService).Assembly);
            options.AddOpenBehavior(typeof(ValidationBehavior<,>));
        });
        services.AddValidatorsFromAssembly(typeof(PaymentCreationService).Assembly, includeInternalTypes: true);
        services.AddSingleton<IPaymentRepository>(repository);
        services.AddSingleton<IPaymentLockService>(new LockService(repository));
        services.AddSingleton<ITransactionMethodRepository, Methods>();
        services.AddSingleton<IOrderOwnershipPort, Source>();
        services.AddSingleton<IRepairOwnershipPort, Source>();
        services.AddSingleton<IPaymentAmountPort, Source>();
        services.AddSingleton<IExecuteAtomically>(new Transaction(repository));
        services.AddScoped<PaymentOwnershipService>();
        services.AddScoped<PaymentCreationService>();
        services.AddScoped<IPaymentCreateContract, PaymentCreateContract>();
        services.AddScoped<IPaymentReplaceContract, PaymentReplaceContract>();
        return services.BuildServiceProvider();
    }

    private sealed class Source : IOrderOwnershipPort, IRepairOwnershipPort, IPaymentAmountPort
    {
        public Task<bool> IsOwnedByCustomerAsync(Guid refId, Guid customerId, CancellationToken cancellationToken = default) => Task.FromResult(true);
        public Task<long> GetAmountAsync(PaymentType type, Guid refId, CancellationToken cancellationToken = default) => Task.FromResult(100_000L);
    }

    private sealed class Methods : ITransactionMethodRepository
    {
        internal static readonly Guid Cash = Guid.NewGuid();
        internal static readonly Guid Online = Guid.NewGuid();
        internal static readonly Guid RemovedOnline = Guid.NewGuid();
        public Task<TransactionMethod?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
        {
            TransactionMethod? method = null;
            if (id == Cash || id == Online || id == RemovedOnline)
            {
                string code = id == RemovedOnline ? "MOMO" : "VNPAY";
                method = new TransactionMethod(id, "Test", id == Cash ? TransactionMethodType.CASH : TransactionMethodType.ONLINE, code);
            }
            return Task.FromResult(method);
        }
        public Task<List<TransactionMethod>> GetAllAsync(CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<bool> AnyAsync(CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }

    private sealed class Transaction : IExecuteAtomically
    {
        private readonly Repository _repository;
        public Transaction(Repository repository)
        {
            _repository = repository;
        }
        public async Task<T> ExecuteAtomicallyAsync<T>(Func<Task<T>> mainTask, CancellationToken cancellationToken = default)
        {
            _repository.InTransaction = true;
            try
            {
                T result = await mainTask();
                _repository.CommitCount++;
                return result;
            }
            finally
            {
                _repository.InTransaction = false;
            }
        }
    }

    private sealed class LockService : IPaymentLockService
    {
        public async Task<bool> TryLockReferenceAsync(PaymentType type, Guid refId, CancellationToken cancellationToken = default)
        {
            await LockReferenceAsync(type, refId, cancellationToken);
            return true;
        }
        private readonly Repository _repository;

        public LockService(Repository repository)
        {
            _repository = repository;
        }

        public Task LockReferenceAsync(PaymentType type, Guid refId, CancellationToken cancellationToken = default)
        {
            Assert.True(_repository.InTransaction);
            _repository.LockCount++;
            return Task.CompletedTask;
        }
    }

    private sealed class Repository : IPaymentRepository
    {
        internal List<Payment> Items { get; } = new List<Payment>();
        internal bool InTransaction { get; set; }
        internal int LockCount { get; set; }
        internal int RowLockCount { get; set; }
        internal int CommitCount { get; set; }
        public Task<Payment?> GetByIdForUpdateAsync(Guid id, CancellationToken cancellationToken = default)
        {
            Assert.True(InTransaction);
            RowLockCount++;
            return Task.FromResult(Items.SingleOrDefault(item => item.Id == id));
        }
        public Task UpdateAsync(Payment payment, CancellationToken cancellationToken = default)
        {
            Assert.True(InTransaction);
            return Task.CompletedTask;
        }
        public Task AddAsync(Payment payment, CancellationToken cancellationToken = default)
        {
            Assert.True(InTransaction);
            Items.Add(payment);
            return Task.CompletedTask;
        }
        public Task<List<Payment>> GetByRefIdAsync(Guid refId, PaymentType type, CancellationToken cancellationToken = default)
            => Task.FromResult(Items.Where(item => item.Type == type && (item.OrderId == refId || item.RepairRequestId == refId)).ToList());
        public Task<Payment?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<List<Payment>> GetAllAsync(CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<(List<Payment> Items, int TotalCount)> GetPageAsync(int pageNumber, int pageSize, PaymentType? type,
            TransactionStatus? status, Guid? refId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }
}
