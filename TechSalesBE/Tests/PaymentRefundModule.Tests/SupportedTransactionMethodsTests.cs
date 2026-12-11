using CommonModule.BusinessExceptions;
using PaymentRefundModule.Application.Repositories;
using PaymentRefundModule.Application.Services;
using PaymentRefundModule.Application.UseCases.GetTransactionMethodById;
using PaymentRefundModule.Application.UseCases.GetTransactionMethods;
using PaymentRefundModule.Domain.Entities;
using PaymentRefundModule.Domain.Enums;
using Xunit;

namespace PaymentRefundModule.Tests;

public sealed class SupportedTransactionMethodsTests
{
    [Fact]
    public async Task ListOffersOnlyCashAndVnpayEvenWhenRemovedGatewayStillExistsInDatabase()
    {
        Methods methods = new Methods();
        GetTransactionMethods_UCHandler handler = new GetTransactionMethods_UCHandler(methods, new Transaction());
        GetTransactionMethods_UCOutput output = await handler.Handle(new GetTransactionMethods_UCInput(), default);
        Assert.Equal(2, output.TransactionMethods.Count);
        Assert.Contains(output.TransactionMethods, method => method.Type == "CASH");
        Assert.Contains(output.TransactionMethods, method => method.Code == " vnpay ");
        Assert.DoesNotContain(output.TransactionMethods, method => method.Id == methods.Removed.Id.ToString());
    }

    [Fact]
    public async Task RemovedMethodCannotBeSelectedById()
    {
        Methods methods = new Methods();
        GetTransactionMethodById_UCHandler handler = new GetTransactionMethodById_UCHandler(methods, new Transaction());
        BusinessException error = await Assert.ThrowsAsync<BusinessException>(() => handler.Handle(
            new GetTransactionMethodById_UCInput(methods.Removed.Id), default));
        Assert.Equal(BusinessExceptionCode.NOT_FOUND, error.Code);
    }

    private sealed class Methods : ITransactionMethodRepository
    {
        public TransactionMethod Removed { get; } = new TransactionMethod(Guid.NewGuid(), "MoMo", TransactionMethodType.ONLINE, "MOMO");
        private readonly TransactionMethod _cash = new TransactionMethod(Guid.NewGuid(), "Cash", TransactionMethodType.CASH, "CASH");
        private readonly TransactionMethod _vnpay = new TransactionMethod(Guid.NewGuid(), "VNPay", TransactionMethodType.ONLINE, " vnpay ");

        public Task<TransactionMethod?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
        {
            return Task.FromResult<TransactionMethod?>(id == Removed.Id ? Removed : null);
        }

        public Task<List<TransactionMethod>> GetAllAsync(CancellationToken cancellationToken = default)
        {
            return Task.FromResult(new List<TransactionMethod> { Removed, _cash, _vnpay });
        }

        public Task<bool> AnyAsync(CancellationToken cancellationToken = default) => Task.FromResult(true);
    }

    private sealed class Transaction : IExecuteAtomically
    {
        public Task<T> ExecuteAtomicallyAsync<T>(Func<Task<T>> mainTask, CancellationToken cancellationToken = default)
        {
            return mainTask();
        }
    }
}
