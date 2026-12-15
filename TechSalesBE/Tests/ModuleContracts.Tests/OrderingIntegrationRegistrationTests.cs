using AuthModule.Application.Ports;
using CartModule.Application.Ports;
using CatalogModule.Application.Ports;
using InventoryModule.Application.Ports;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using OrderingModule.Application.Ports;
using PaymentRefundModule.Application.Ports;
using TechSalesBE.WebAPI.Integration;
using Xunit;

namespace ModuleContracts.Tests;

public sealed class OrderingIntegrationRegistrationTests
{
    [Theory]
    [InlineData("Development")]
    [InlineData("Test")]
    [InlineData("Testing")]
    public void All_environments_register_real_ordering_adapters_as_scoped(string environmentName)
    {
        ServiceCollection services = new ServiceCollection();

        IntegrationRegistration.RegisterModule(services, CreateEnvironment(environmentName));

        AssertScopedRegistration<IOrderingInventory, OrderingInventoryAdapter>(services);
        AssertScopedRegistration<IOrderingPayments, OrderingPaymentsAdapter>(services);
        AssertScopedRegistration<IOrderingPaymentCreation, OrderingPaymentCreationAdapter>(services);
    }

    [Fact]
    public void Production_registers_real_ordering_adapters()
    {
        ServiceCollection services = new ServiceCollection();

        IntegrationRegistration.RegisterModule(services, CreateEnvironment("Production"));

        AssertScopedRegistration<IOrderingInventory, OrderingInventoryAdapter>(services);
        AssertScopedRegistration<IOrderingPayments, OrderingPaymentsAdapter>(services);
        AssertScopedRegistration<IOrderingPaymentCreation, OrderingPaymentCreationAdapter>(services);
    }

    [Fact]
    public void Existing_adapters_remain_registered_as_scoped()
    {
        ServiceCollection services = new ServiceCollection();

        IntegrationRegistration.RegisterModule(services, CreateEnvironment("Production"));

        AssertScopedRegistration<IAuthEmailAdapter, AuthEmailAdapter>(services);
        AssertScopedRegistration<IProductRatings, ProductRatingsAdapter>(services);
        AssertScopedRegistration<IOrderOwnershipPort, OrderOwnershipAdapter>(services);
        AssertScopedRegistration<IRepairOwnershipPort, RepairOwnershipAdapter>(services);
        AssertScopedRegistration<IPaymentAmountPort, PaymentAmountAdapter>(services);
        AssertScopedRegistration<ICartProducts, CartProductsAdapter>(services);
        AssertScopedRegistration<IInventoryProducts, InventoryProductsAdapter>(services);
        AssertScopedRegistration<CatalogModule.Application.Ports.IProductInventory, ProductInventoryAdapter>(services);
    }

    private static void AssertScopedRegistration<TService, TImplementation>(IServiceCollection services)
        where TService : class
        where TImplementation : class
    {
        ServiceDescriptor descriptor = Assert.Single(services, item => item.ServiceType == typeof(TService));

        Assert.Equal(typeof(TImplementation), descriptor.ImplementationType);
        Assert.Equal(ServiceLifetime.Scoped, descriptor.Lifetime);
    }

    private static IHostEnvironment CreateEnvironment(string environmentName)
    {
        return WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = environmentName }).Environment;
    }
}
