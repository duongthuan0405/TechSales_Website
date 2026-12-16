using Microsoft.Extensions.DependencyInjection;
using OrderingModule.Application.Ports;

namespace TechSalesBE.WebAPI.Integration;

internal static class OrderingFixtureRegistration
{
    internal static void Register(IServiceCollection services)
    {
        services.AddSingleton<OrderingCheckoutMockData>();
        services.AddScoped<IOrderingProducts, MockOrderingProductsAdapter>();
        services.AddScoped<IOrderingShipping, MockOrderingShippingAdapter>();
        services.AddScoped<IOrderingPromotions, MockOrderingPromotionsAdapter>();
        services.AddScoped<IOrderingCart, MockOrderingCartAdapter>();
        services.AddScoped<IOrderingInventory, MockOrderingInventoryAdapter>();
        services.AddScoped<IOrderingPayments, MockOrderingPaymentsAdapter>();
        services.AddScoped<IOrderingPaymentCreation, MockOrderingPaymentCreationAdapter>();
        services.AddScoped<IOrderingCancellationPayments, FixtureCancellationPayments>();
    }

    private sealed class FixtureCancellationPayments : IOrderingCancellationPayments
    {
        public Task ReconcileAsync(Guid orderId, CancellationToken cancellationToken)
        {
            // Ordering-only fixtures do not start Payment persistence or gateway reconciliation.
            return Task.CompletedTask;
        }
    }
}
