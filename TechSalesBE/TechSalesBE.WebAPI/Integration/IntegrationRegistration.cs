using AuthModule.Application.Ports;
using PaymentRefundModule.Application.Ports;
using OrderingModule.Application.Ports;

namespace TechSalesBE.WebAPI.Integration;

internal static class IntegrationRegistration
{
    internal static IServiceCollection RegisterModule(IServiceCollection services)
    {
        services.AddScoped<IAuthEmailAdapter, AuthEmailAdapter>();
        services.AddScoped<CatalogModule.Application.Ports.IProductRatings, ProductRatingsAdapter>();
        services.AddScoped<IOrderOwnershipPort, OrderOwnershipAdapter>();
        services.AddScoped<IRepairOwnershipPort, RepairOwnershipAdapter>();
        services.AddScoped<IPaymentAmountPort, PaymentAmountAdapter>();
        services.AddScoped<CartModule.Application.Ports.ICartProducts, CartProductsAdapter>();
        services.AddScoped<InventoryModule.Application.Ports.IInventoryProducts, InventoryProductsAdapter>();
        services.AddScoped<CatalogModule.Application.Ports.IProductInventory, ProductInventoryAdapter>();
        // TODO: Các luồng Ordering mới dùng mock tuần này; nối contract provider khi ghép thật.
        services.AddSingleton<OrderingCheckoutMockData>();
        services.AddScoped<IOrderingProducts, OrderingProductsAdapter>();
        services.AddScoped<IOrderingShipping, OrderingShippingAdapter>();
        services.AddScoped<IOrderingPromotions, OrderingPromotionsAdapter>();
        services.AddScoped<IOrderingCart, OrderingCartAdapter>();
        services.AddScoped<IOrderingInventory, OrderingInventoryAdapter>();
        return services;
    }
}
