using AfterSaleModule.Infrastructure.Persistence;
using AfterSaleModule.Application.Behaviors;
using AfterSaleModule.Application.Repositories;
using AfterSaleModule.Application.Services;
using AfterSaleModule.Infrastructure.Repositories;
using AfterSaleModule.Infrastructure.Services;
using CommonModule.Application.Behaviors;
using CommonModule.Presentation.Configuration;
using FluentValidation;
using MediatR;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace AfterSaleModule.Presentation.ModuleRegistration;

public static class ModuleRegistration
{

    public static IServiceCollection RegisterModule(
        this IServiceCollection services, IConfiguration configuration)
    {
        services.AddAfterSalePersistence(configuration);
        services.AddScoped<AfterSaleModule.Contracts.IAfterSaleWorkCounts, AfterSaleWorkCountsQuery>();
        services.AddScoped<AfterSaleModule.Contracts.IReturnRefundSummary, ReturnRefundSummaryQuery>();
        services.AddScoped<AfterSaleModule.Contracts.IReturnRefundCandidates, ReturnRefundCandidates>();
        services.AddVietnameseResponses();
        services.AddScoped<IAfterSaleSerialHistoryRepository, AfterSaleSerialHistoryRepository>();
        services.AddScoped<AfterSaleSerialLookup>();
        services.AddScoped<IReturnTicketRepository, ReturnTicketRepository>();
        services.AddScoped<IRepairTicketRepository, RepairTicketRepository>();
        services.AddScoped<IAfterSaleIntakeTransaction, AfterSaleIntakeTransaction>();
        services.AddScoped<IAfterSaleTicketTransaction, AfterSaleTicketTransaction>();
        services.TryAddSingleton<TimeProvider>(TimeProvider.System);
        services.AddMediatR(options =>
        {
            options.RegisterServicesFromAssembly(typeof(ModuleRegistration).Assembly);
        });
        services.AddValidatorsFromAssembly(typeof(ModuleRegistration).Assembly, includeInternalTypes: true);
        services.TryAddEnumerable(ServiceDescriptor.Transient(typeof(IPipelineBehavior<,>), typeof(ValidationBehavior<,>)));
        services.TryAddEnumerable(ServiceDescriptor.Transient(typeof(IPipelineBehavior<,>), typeof(AfterSaleNotificationBehavior<,>)));
        services.AddAuthorization();
        services.AddControllers().AddApplicationPart(typeof(ModuleRegistration).Assembly);
        services.AddScoped<AfterSaleModule.Contracts.IRepairPaymentQuery, AfterSaleModule.Infrastructure.RepairPaymentQuery>();
        return services;
    }
}
