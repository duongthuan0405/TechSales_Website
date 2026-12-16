using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using PromotionModule.Contracts;
using PromotionModule.Infrastructure.Services;

namespace PromotionModule.Presentation.ModuleRegistration;

public static class OrderVoucherReportingRegistration
{
    public static IServiceCollection AddOrderVoucherReportingQuery(this IServiceCollection services)
    {
        services.TryAddScoped<IOrderVoucherReportingQuery, OrderVoucherReportingQuery>();
        return services;
    }
}
