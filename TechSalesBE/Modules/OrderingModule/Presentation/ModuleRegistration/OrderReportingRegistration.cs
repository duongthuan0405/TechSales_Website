using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using OrderingModule.Contracts;
using OrderingModule.Infrastructure.Services;

namespace OrderingModule.Presentation.ModuleRegistration;

public static class OrderReportingRegistration
{
    public static IServiceCollection AddOrderReportingQuery(this IServiceCollection services)
    {
        services.TryAddScoped<IOrderReportingQuery, OrderReportingQuery>();
        return services;
    }
}
