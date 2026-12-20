using PaymentRefundModule.Application.Repositories;
using PaymentRefundModule.Application.Behaviors;
using MediatR;
using PaymentRefundModule.Application.Ports;
using PaymentRefundModule.Application.Services;
using PaymentRefundModule.Application.Services.Payments;
using PaymentRefundModule.Infrastructure.Payments;
using PaymentRefundModule.Infrastructure.Payments.Vnpay;
using PaymentRefundModule.Infrastructure.Services;
using PaymentRefundModule.Infrastructure.Repositories;
using PaymentRefundModule.Infrastructure.Persistence;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using FluentValidation;
using PaymentRefundModule.Presentation.Contracts.CreatePayment;
using PaymentRefundModule.Presentation.Contracts.ReplacePayment;

namespace PaymentRefundModule.Presentation.ModuleRegistration;

public static class ModuleRegistration
{

    public static IServiceCollection RegisterModule(
        this IServiceCollection services, IConfiguration configuration)
    {
        services.AddPaymentRefundPersistence(configuration);
        services.TryAddScoped<IPaymentActivityLog, UnavailablePaymentActivityLog>();
        services.AddScoped<PaymentRefundModule.Contracts.IPaymentRefundWorkCounts, PaymentRefundWorkCountsQuery>();
        services.AddOptions<VnpayOptions>()
            .Bind(configuration.GetSection(VnpayOptions.SectionName));
        services.AddScoped<ITransactionMethodRepository, TransactionMethodRepository>();
        services.AddScoped<IPaymentRepository, PaymentRepository>();
        services.AddScoped<IRefundManagementService, RefundManagementService>();
        services.AddScoped<PaymentRefundModule.Contracts.IAfterSalePaymentStatusQuery, AfterSalePaymentStatusQuery>();
        services.AddScoped<IReturnRefundCreation, ReturnRefundCreation>();
        services.AddHostedService<ReturnRefundWorker>();
        services.AddScoped<PaymentRefundModule.Contracts.IOrderCancellationPayments, OrderCancellationPayments>();
        services.AddHostedService<CancelledOrderPaymentWorker>();
        services.AddScoped<PaymentOwnershipService>();
        services.AddScoped<PaymentCreationService>();
        services.AddScoped<PaymentRefundModule.Contracts.IPaymentNotificationQuery, PaymentRefundModule.Infrastructure.Services.PaymentNotificationQuery>();
        services.AddScoped<PaymentCheckoutService>();
        services.AddScoped<IVnpayNotificationVerifier, VnpayNotificationVerifier>();
        services.AddScoped<IPaymentLockService, PaymentLockService>();
        services.AddHttpClient<VnpayPaymentStrategy>(client => client.Timeout = TimeSpan.FromSeconds(30));
        services.AddScoped<IPaymentGatewayStrategy>(provider => provider.GetRequiredService<VnpayPaymentStrategy>());
        services.AddScoped<IPaymentGatewayFactory, PaymentGatewayFactory>();
        services.AddScoped<IPaymentCreateContract, PaymentCreateContract>();
        services.AddScoped<IPaymentReplaceContract, PaymentReplaceContract>();
        services.AddScoped<IExecuteAtomically, ExecuteAtomically>();
        services.AddMediatR(options =>
        {
            options.RegisterServicesFromAssembly(typeof(ModuleRegistration).Assembly);
        });
        services.TryAddEnumerable(ServiceDescriptor.Transient(typeof(IPipelineBehavior<,>), typeof(PaymentNotificationBehavior<,>)));
        services.AddValidatorsFromAssembly(typeof(ModuleRegistration).Assembly, includeInternalTypes: true);
        services.AddControllers().AddApplicationPart(typeof(ModuleRegistration).Assembly);
        services.AddScoped<PaymentRefundModule.Contracts.IOrderPaymentStatus, PaymentRefundModule.Infrastructure.Services.OrderPaymentStatus>();
        return services;
    }
}
