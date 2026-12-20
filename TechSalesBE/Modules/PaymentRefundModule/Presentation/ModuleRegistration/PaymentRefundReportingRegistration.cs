using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using PaymentRefundModule.Contracts;
using PaymentRefundModule.Infrastructure.Services;

namespace PaymentRefundModule.Presentation.ModuleRegistration;

public static class PaymentRefundReportingRegistration
{
    public static IServiceCollection AddPaymentRefundReportingQuery(this IServiceCollection services)
    {
        services.TryAddScoped<IPaymentRefundReportingQuery, PaymentRefundReportingQuery>();
        return services;
    }
}
