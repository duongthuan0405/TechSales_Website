using OrderingModule.Contracts;
using PromotionModule.Contracts;
using ReportingModule.Application.Exceptions;
using ReportingModule.Application.Ports;
using ReportingModule.Domain.ValueObjects;

namespace TechSalesBE.WebAPI.Integration;

internal sealed class ReportingProductSalesAdapter : IProductSalesSource
{
    private readonly IOrderReportingQuery _orders;
    private readonly ReportingRevenueInputs _inputs;
    private readonly IOrderVoucherReportingQuery _vouchers;

    public ReportingProductSalesAdapter(IOrderReportingQuery orders, ReportingRevenueInputs inputs,
        IOrderVoucherReportingQuery vouchers)
    {
        _orders = orders;
        _inputs = inputs;
        _vouchers = vouchers;
    }

    public async Task<ProductSalesSourceData> ReadAsync(DateTimeOffset fromInclusive, DateTimeOffset toExclusive,
        CancellationToken cancellationToken)
    {
        try
        {
            List<RevenueOrder> orders = await _inputs.ReadOrdersAsync(toExclusive, [], cancellationToken);
            List<Guid> ids = orders.Select(row => row.Id).ToList();
            List<RevenuePayment> payments = await _inputs.ReadPaymentsAsync(ids, [], cancellationToken);
            List<OrderReportingGoods> goods = await _orders.GetGoodsByOrderIdsAsync(ids, cancellationToken);
            Dictionary<Guid, OrderReportingGoods> goodsByOrder = goods.ToDictionary(row => row.OrderId);
            List<Guid> discountedOrderIds = goods.Where(row => row.OrderDiscountAmount > 0)
                .Select(row => row.OrderId).ToList();
            List<OrderGoodsDiscount> discounts = [];
            if (discountedOrderIds.Count > 0)
            {
                discounts = await _vouchers.GetAppliedGoodsDiscountsAsync(discountedOrderIds, cancellationToken);
            }
            Dictionary<Guid, long> discountByOrder = discounts.ToDictionary(row => row.OrderId, row => row.Amount);
            List<ProductSalesOrder> sources = orders.Select(order =>
            {
                OrderReportingGoods? details = goodsByOrder.GetValueOrDefault(order.Id);
                // TODO: Map snapshot hãng và danh mục lúc bán khi Ordering cung cấp.
                // Khi thiếu snapshot, báo cáo dùng phân loại Catalog hiện tại theo phân công 06.
                List<ProductSalesLine> lines = details?.Lines.Select(line => new ProductSalesLine(
                    line.ProductId, line.ProductId, line.UnitPrice, line.Quantity, null)).ToList() ?? [];
                return new ProductSalesOrder(order, lines, GetGoodsDiscount(details, discountByOrder));
            }).ToList();
            return new ProductSalesSourceData(sources, payments);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            throw new ProductSalesSourceUnavailableException(exception);
        }
    }

    private static long? GetGoodsDiscount(OrderReportingGoods? goods, Dictionary<Guid, long> discountByOrder)
    {
        if (goods == null || goods.OrderDiscountAmount == 0)
        {
            return goods?.OrderDiscountAmount;
        }

        return discountByOrder.TryGetValue(goods.OrderId, out long goodsAmount) && goodsAmount == goods.OrderDiscountAmount
            ? goodsAmount
            : null;
    }
}
