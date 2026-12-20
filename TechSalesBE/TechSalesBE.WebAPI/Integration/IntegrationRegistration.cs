using AuthModule.Application.Ports;
using AfterSaleModule.Application.Ports;
using OrderingModule.Application.Ports;
using OrderingModule.Presentation.ModuleRegistration;
using PaymentRefundModule.Application.Ports;
using PaymentRefundModule.Presentation.ModuleRegistration;
using ReviewNotificationModule.Application.Ports;
using ReportingModule.Application.Ports;
using AfterSaleModule.Presentation.ModuleRegistration;
using PromotionModule.Presentation.ModuleRegistration;

namespace TechSalesBE.WebAPI.Integration;

internal static class IntegrationRegistration
{
    internal static IServiceCollection RegisterModule(IServiceCollection services, IHostEnvironment? environment = null)
    {
        services.AddHttpContextAccessor();
        services.AddScoped<AfterSaleModule.Application.Ports.IAfterSaleOrders, AfterSaleOrdersAdapter>();
        services.AddScoped<AfterSaleModule.Application.Ports.IReturnOrderPricing, ReturnOrderPricingAdapter>();
        services.AddScoped<AfterSaleModule.Application.Ports.IReturnInventory, ReturnInventoryAdapter>();
        services.AddScoped<AfterSaleModule.Application.Ports.IAfterSaleFinancialStatus, AfterSaleFinancialStatusAdapter>();
        services.AddScoped<AfterSaleModule.Application.Ports.IAfterSaleInventory, AfterSaleInventoryAdapter>();
        services.AddScoped<IAuthEmailAdapter, AuthEmailAdapter>();
        services.AddScoped<CatalogModule.Application.Ports.IProductRatings, ProductRatingsAdapter>();
        services.AddScoped<IReviewOrders, ReviewOrdersAdapter>();
        services.AddScoped<IReviewUsers, ReviewUsersAdapter>();
        services.AddScoped<IOrderOwnershipPort, OrderOwnershipAdapter>();
        services.AddScoped<IRepairOwnershipPort, RepairOwnershipAdapter>();
        services.AddScoped<IPaymentAmountPort, PaymentAmountAdapter>();
        services.AddScoped<IPaymentReferenceQuery, PaymentReferenceAdapter>();
        services.AddScoped<CartModule.Application.Ports.ICartProducts, CartProductsAdapter>();
        services.AddScoped<InventoryModule.Application.Ports.IInventoryProducts, InventoryProductsAdapter>();
        services.AddScoped<CatalogModule.Application.Ports.IProductInventory, ProductInventoryAdapter>();

        services.AddScoped<IOrderingInventory, OrderingInventoryAdapter>();
        services.AddScoped<IOrderSerialSuggestions, OrderSerialSuggestionsAdapter>();
        services.AddScoped<IOrderingPayments, OrderingPaymentsAdapter>();
        services.AddScoped<IOrderingCancellationPayments, OrderingCancellationPaymentsAdapter>();
        services.AddScoped<ICancelledOrderQuery, CancelledOrderQueryAdapter>();
        services.AddScoped<IManagedPaymentReferenceSource, ManagedPaymentReferenceSourceAdapter>();
        services.AddScoped<IReturnRefundSource, ReturnRefundSourceAdapter>();
        services.AddScoped<IPaymentActivityLog, PaymentActivityLogAdapter>();
        services.AddScoped<NotificationEventRouter>();
        services.AddScoped<IOrderNotifications, OrderNotificationsAdapter>();
        services.AddScoped<IAfterSaleNotifications, AfterSaleNotificationsAdapter>();
        services.AddScoped<IPaymentNotifications, PaymentNotificationsAdapter>();
        services.AddScoped<IReviewNotifications, ReviewNotificationsAdapter>();
        services.AddScoped<IOrderingPaymentCreation, OrderingPaymentCreationAdapter>();
        services.AddScoped<IOrderingProducts, OrderingProductsAdapter>();
        services.AddScoped<IOrderingShipping, OrderingShippingAdapter>();
        services.AddScoped<IOrderingPromotions, OrderingPromotionsAdapter>();
        services.AddScoped<IOrderingCart, OrderingCartAdapter>();
        services.AddScoped<ReportingProductCatalogAdapter>();
        services.AddScoped<IReportingProductNames>(provider => provider.GetRequiredService<ReportingProductCatalogAdapter>());
        services.AddScoped<IReportingProductCategories>(provider => provider.GetRequiredService<ReportingProductCatalogAdapter>());
        services.AddScoped<IReportingProductBrands>(provider => provider.GetRequiredService<ReportingProductCatalogAdapter>());
        services.AddOrderReportingQuery();
        services.AddScoped<IOrderStatisticsSource, ReportingOrdersAdapter>();
        services.AddScoped<IStaffWorkSource, ReportingStaffWorkAdapter>();
        services.AddAfterSaleReportingQuery();
        services.AddPaymentRefundReportingQuery();
        services.AddScoped<ReportingPaymentRefundAdapter>();
        services.AddScoped<ICashFlowTransactions>(provider => provider.GetRequiredService<ReportingPaymentRefundAdapter>());
        services.AddScoped<IOrderStatisticsPayments>(provider => provider.GetRequiredService<ReportingPaymentRefundAdapter>());
        services.AddScoped<IRefundStatisticsSource, ReportingRefundStatisticsAdapter>();
        services.AddScoped<ReportingRevenueInputs>();
        services.AddScoped<IRevenueSource, ReportingRevenueAdapter>();
        services.AddOrderVoucherReportingQuery();
        services.AddScoped<IProductSalesSource, ReportingProductSalesAdapter>();
        return services;
    }
}
