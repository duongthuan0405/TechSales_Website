using CommonModule.BusinessExceptions;
using Microsoft.Extensions.Options;
using PaymentRefundModule.Application.Repositories;
using PaymentRefundModule.Domain.Entities;
using PaymentRefundModule.Domain.Enums;
using PaymentRefundModule.Application.Services.Payments;
using PaymentRefundModule.Infrastructure.Payments;
using PaymentRefundModule.Infrastructure.Payments.Vnpay;
using Xunit;

namespace PaymentRefundModule.Tests;

public sealed class PaymentGatewayFactoryTests
{
    [Theory]
    [InlineData("VNPAY")]
    [InlineData(" vnpay ")]
    public async Task ResolvesVnpay(string code)
    {
        Guid methodId = Guid.NewGuid();
        VnpayPaymentStrategy strategy = new VnpayPaymentStrategy(new HttpClient(), Options.Create(new VnpayOptions()));
        Methods methods = new Methods(new TransactionMethod(methodId, "VNPAY", TransactionMethodType.ONLINE, code));
        PaymentGatewayFactory factory = new PaymentGatewayFactory(methods,
            new List<IPaymentGatewayStrategy> { strategy });

        Assert.Same(strategy, await factory.GetStrategyAsync(methodId));
    }

    [Theory]
    [InlineData("VNPAY")]
    [InlineData("Vnpay")]
    [InlineData(" vnpay ")]
    public async Task ResolvesStrategyFromMethodCode(string code)
    {
        VnpayPaymentStrategy strategy = CreateVnpayStrategy();
        Guid methodId = Guid.NewGuid();
        Methods methods = new Methods(new TransactionMethod(methodId, "Online", TransactionMethodType.ONLINE, code));
        PaymentGatewayFactory factory = new PaymentGatewayFactory(methods, new List<IPaymentGatewayStrategy> { strategy });

        Assert.Same(strategy, await factory.GetStrategyAsync(methodId));
        Assert.Equal(methodId, methods.RequestedId);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("UNKNOWN")]
    [InlineData("MOMO")]
    [InlineData(" momo ")]
    public async Task RejectsMissingOrUnsupportedCode(string? code)
    {
        Guid methodId = Guid.NewGuid();
        Methods methods = new Methods(new TransactionMethod(methodId, "Online", TransactionMethodType.ONLINE, code));
        PaymentGatewayFactory factory = new PaymentGatewayFactory(methods, new List<IPaymentGatewayStrategy> { CreateVnpayStrategy() });

        await Assert.ThrowsAsync<BusinessException>(() => factory.GetStrategyAsync(methodId));
    }

    [Fact]
    public async Task RejectsUnknownMethod()
    {
        PaymentGatewayFactory factory = new PaymentGatewayFactory(new Methods(null), new List<IPaymentGatewayStrategy> { CreateVnpayStrategy() });

        BusinessException exception = await Assert.ThrowsAsync<BusinessException>(() => factory.GetStrategyAsync(Guid.NewGuid()));
        Assert.Equal(BusinessExceptionCode.NOT_FOUND, exception.Code);
    }

    private static VnpayPaymentStrategy CreateVnpayStrategy()
    {
        return new VnpayPaymentStrategy(new HttpClient(), Options.Create(new VnpayOptions()));
    }

    private sealed class Methods : ITransactionMethodRepository
    {
        private readonly TransactionMethod? _method;
        public Guid RequestedId { get; private set; }

        public Methods(TransactionMethod? method)
        {
            _method = method;
        }

        public Task<TransactionMethod?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
        {
            RequestedId = id;
            return Task.FromResult(_method);
        }

        public Task<List<TransactionMethod>> GetAllAsync(CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<bool> AnyAsync(CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }
}
