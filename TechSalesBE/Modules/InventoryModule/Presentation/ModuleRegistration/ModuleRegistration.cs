using CommonModule.Application.Behaviors;
using FluentValidation;
using InventoryModule.Application.Repositories;
using InventoryModule.Application.Services;
using InventoryModule.Infrastructure.Persistence;
using InventoryModule.Infrastructure.Repositories;
using InventoryModule.Infrastructure.Services;
using MediatR;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace InventoryModule.Presentation.ModuleRegistration;

public static class ModuleRegistration
{
    public static IServiceCollection RegisterModule(
        this IServiceCollection services, IConfiguration configuration)
    {
        services.AddInventoryPersistence(configuration);
        services.AddScoped<InventoryModule.Contracts.IReturnInventory, ReturnInventory>();
        services.AddScoped<IReturnStockStore, ReturnStockStore>();
        services.AddScoped<InventoryModule.Contracts.ISerialUnitQuery, SerialUnitQuery>();
        services.AddScoped<InventoryModule.Contracts.IInventoryQuery, InventoryQuery>();
        services.AddScoped<InventoryModule.Contracts.IAvailableProductUnits, AvailableProductUnits>();
        services.AddScoped<IInventoryRepository, InventoryRepository>();
        services.AddScoped<IProductUnitReader, ProductUnitReader>();
        services.AddScoped<IExecuteAtomically, ExecuteAtomically>();
        services.AddScoped<IStockImportWorkbookReader, XlsxStockImportReader>();
        services.AddScoped<StockReceiver>();
        services.AddControllers().AddApplicationPart(typeof(ModuleRegistration).Assembly);
        services.AddMediatR(options =>
        {
            options.RegisterServicesFromAssembly(typeof(ModuleRegistration).Assembly);
        });
        services.TryAddEnumerable(
            ServiceDescriptor.Transient(typeof(IPipelineBehavior<,>), typeof(ValidationBehavior<,>)));
        services.AddValidatorsFromAssembly(typeof(ModuleRegistration).Assembly, includeInternalTypes: true);
        services.AddScoped<InventoryModule.Contracts.IOrderInventory, InventoryModule.Application.Services.OrderInventory>();
        services.AddScoped<InventoryModule.Application.Services.IOrderInventoryStore, InventoryModule.Infrastructure.Services.OrderInventoryStore>();
        return services;
    }
}
