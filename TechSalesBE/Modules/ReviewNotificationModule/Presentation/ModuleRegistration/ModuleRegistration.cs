using CommonModule.Application.Behaviors;
using FluentValidation;
using MediatR;
using ReviewNotificationModule.Application.Repositories;
using ReviewNotificationModule.Contracts;
using ReviewNotificationModule.Infrastructure.Persistence;
using ReviewNotificationModule.Infrastructure.Repositories;
using ReviewNotificationModule.Infrastructure.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace ReviewNotificationModule.Presentation.ModuleRegistration;

public static class ModuleRegistration
{

    public static IServiceCollection RegisterModule(
        this IServiceCollection services, IConfiguration configuration)
    {
        services.AddReviewNotificationPersistence(configuration);
        services.AddScoped<IReviewRepository, ReviewRepository>();
        services.AddScoped<IReviewUnitOfWork, ReviewUnitOfWork>();
        services.AddMediatR(options => options.RegisterServicesFromAssembly(typeof(ModuleRegistration).Assembly));
        services.AddValidatorsFromAssembly(typeof(ModuleRegistration).Assembly, includeInternalTypes: true);
        services.TryAddEnumerable(ServiceDescriptor.Transient(typeof(IPipelineBehavior<,>), typeof(ValidationBehavior<,>)));
        services.AddScoped<IProductRatings, ProductRatings>();
        services.AddScoped<NotificationCenter>();
        services.AddScoped<ReviewNotificationModule.Contracts.INotificationPublisher>(provider => provider.GetRequiredService<NotificationCenter>());
        services.AddScoped<INotificationCenter>(provider => provider.GetRequiredService<NotificationCenter>());
        services.AddControllers().AddApplicationPart(typeof(ModuleRegistration).Assembly);
        return services;
    }
}
