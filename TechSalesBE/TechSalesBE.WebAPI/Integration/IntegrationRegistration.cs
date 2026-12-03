using AuthModule.Application.Ports;
using OrderingModule.Application.Ports;
using PaymentRefundModule.Application.Ports;

namespace TechSalesBE.WebAPI.Integration;

internal static class IntegrationRegistration
{
    internal static IServiceCollection RegisterModule(IServiceCollection services, IHostEnvironment environment)
    {
        services.AddScoped<IAuthEmailAdapter, AuthEmailAdapter>();
        services.AddScoped<CatalogModule.Application.Ports.IProductRatings, ProductRatingsAdapter>();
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

        return services;
    }
}
