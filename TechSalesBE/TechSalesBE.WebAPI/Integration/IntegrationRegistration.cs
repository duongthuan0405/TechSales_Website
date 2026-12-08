using AuthModule.Application.Ports;
using OrderingModule.Application.Ports;
using PaymentRefundModule.Application.Ports;
using ReviewNotificationModule.Application.Ports;

namespace TechSalesBE.WebAPI.Integration;

internal static class IntegrationRegistration
{
    internal static IServiceCollection RegisterModule(IServiceCollection services, IHostEnvironment environment)
    {
        services.AddScoped<IAuthEmailAdapter, AuthEmailAdapter>();
        services.AddScoped<CatalogModule.Application.Ports.IProductRatings, ProductRatingsAdapter>();
        services.AddScoped<IReviewOrders, ReviewOrdersAdapter>();
        services.AddScoped<IReviewUsers, ReviewUsersAdapter>();
        services.AddScoped<IOrderOwnershipPort, OrderOwnershipAdapter>();
        services.AddScoped<IRepairOwnershipPort, RepairOwnershipAdapter>();
        services.AddScoped<IPaymentAmountPort, PaymentAmountAdapter>();
        services.AddScoped<CartModule.Application.Ports.ICartProducts, CartProductsAdapter>();
        services.AddScoped<InventoryModule.Application.Ports.IInventoryProducts, InventoryProductsAdapter>();
        services.AddScoped<CatalogModule.Application.Ports.IProductInventory, ProductInventoryAdapter>();

        if (environment.IsDevelopment() || environment.IsEnvironment("Test") || environment.IsEnvironment("Testing"))
        {
            services.AddScoped<IOrderingInventory, OrderingInventoryAdapter>();
            services.AddScoped<IOrderingPayments, OrderingPaymentsAdapter>();
        }
        // In other environments these ports remain unregistered until real adapters are available.

        // TODO: Các luồng Ordering mới dùng mock tuần này; nối contract provider khi ghép thật.
        services.AddSingleton<OrderingCheckoutMockData>();
        services.AddScoped<IOrderingProducts, OrderingProductsAdapter>();
        services.AddScoped<IOrderingShipping, OrderingShippingAdapter>();
        services.AddScoped<IOrderingPromotions, OrderingPromotionsAdapter>();
        services.AddScoped<IOrderingCart, OrderingCartAdapter>();
        return services;
    }
}
