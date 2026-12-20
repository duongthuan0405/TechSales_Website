using AfterSaleModule.Contracts;
using AfterSaleModule.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace AfterSaleModule.Presentation.ModuleRegistration;

public static class AfterSaleReportingRegistration
{
    public static IServiceCollection AddAfterSaleReportingQuery(this IServiceCollection services)
    {
        services.TryAddScoped<IAfterSaleReportingQuery, AfterSaleReportingQuery>();
        return services;
    }
}
