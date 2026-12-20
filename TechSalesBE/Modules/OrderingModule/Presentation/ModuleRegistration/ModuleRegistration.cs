using CommonModule.Application.Behaviors;
using FluentValidation;
using MediatR;
using OrderingModule.Application.Repositories;
using OrderingModule.Application.Behaviors;
using OrderingModule.Application.Services;
using OrderingModule.Contracts;
using OrderingModule.Infrastructure.Persistence;
using OrderingModule.Infrastructure.Repositories;
using OrderingModule.Infrastructure.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace OrderingModule.Presentation.ModuleRegistration;

public static class ModuleRegistration
{

    public static IServiceCollection RegisterModule(
        this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOrderingPersistence(configuration);
        services.AddScoped<IOrderWorkCounts, OrderWorkCountsQuery>();
        services.AddScoped<OrderingModule.Contracts.IOrderManagementPaymentQuery, OrderManagementPaymentQuery>();
        services.AddScoped<OrderingModule.Contracts.IOrderCancellationQuery, OrderingModule.Infrastructure.OrderCancellationQuery>();
        services.AddScoped<IOrderSerialSales, OrderSerialSales>();
        services.AddScoped<IOrderReturnPricing, OrderReturnPricing>();
        services.AddScoped<IOrderReturnPricingReader, OrderReturnPricingReader>();
        services.AddScoped<IOrderSerialSaleReader, OrderSerialSaleReader>();
        services.AddScoped<IOrderReviewEligibilityRepository, OrderReviewEligibilityRepository>();
        services.AddScoped<IOrderReviewEligibility, OrderReviewEligibility>();
        services.AddScoped<IOrderRepository, OrderRepository>();
        services.AddScoped<IOrderPaymentQuery, OrderPaymentQuery>();
        services.AddScoped<IExecuteAtomically, ExecuteAtomically>();
        services.AddScoped<CheckoutPreparation>();
        services.TryAddSingleton<TimeProvider>(TimeProvider.System);
        services.AddControllers().AddApplicationPart(typeof(ModuleRegistration).Assembly);
        services.AddMediatR(options =>
        {
            options.RegisterServicesFromAssembly(typeof(ModuleRegistration).Assembly);
        });
        services.AddValidatorsFromAssembly(typeof(ModuleRegistration).Assembly, includeInternalTypes: true);
        services.TryAddEnumerable(
            ServiceDescriptor.Transient(typeof(IPipelineBehavior<,>), typeof(ValidationBehavior<,>)));
        services.TryAddEnumerable(ServiceDescriptor.Transient(typeof(IPipelineBehavior<,>), typeof(OrderNotificationBehavior<,>)));
        return services;
    }
}
