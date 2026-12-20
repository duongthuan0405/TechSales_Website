using CommonModule.Application.Behaviors;
using FluentValidation;
using MediatR;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using ReportingModule.Application.Ports;
using ReportingModule.Application.Repositories;
using ReportingModule.Contracts;
using ReportingModule.Infrastructure;
using ReportingModule.Infrastructure.Persistence;
using ReportingModule.Infrastructure.Persistence.Repositories;
using ReportingModule.Infrastructure.Persistence.Services;

namespace ReportingModule.Presentation.ModuleRegistration;

public static class ModuleRegistration
{
    public static IServiceCollection RegisterModule(IServiceCollection services, IConfiguration configuration)
    {
        services.AddReportingPersistence(configuration);
        services.AddScoped<IActivityLogWriter, ActivityLogWriter>();
        services.AddScoped<IActivityLogRepository, ActivityLogRepository>();
        services.AddMediatR(options =>
        {
            options.RegisterServicesFromAssembly(typeof(ModuleRegistration).Assembly);
        });
        services.AddValidatorsFromAssembly(typeof(ModuleRegistration).Assembly, includeInternalTypes: true);
        services.TryAddEnumerable(
            ServiceDescriptor.Transient(typeof(IPipelineBehavior<,>), typeof(ValidationBehavior<,>)));
        services.TryAddScoped<ICashFlowTransactions, UnavailableCashFlowTransactions>();
        services.TryAddScoped<IStaffWorkSource, UnavailableStaffWorkSource>();
        services.TryAddScoped<IOrderStatisticsSource, UnavailableOrderStatisticsSource>();
        services.TryAddScoped<IOrderStatisticsPayments, UnavailableOrderStatisticsSource>();
        services.TryAddScoped<IRevenueSource, UnavailableRevenueSource>();
        services.TryAddScoped<IRefundStatisticsSource, UnavailableRefundStatisticsSource>();
        services.TryAddScoped<IProductSalesSource, UnavailableProductSalesSource>();
        services.AddControllers().AddApplicationPart(typeof(ModuleRegistration).Assembly);
        return services;
    }
}
