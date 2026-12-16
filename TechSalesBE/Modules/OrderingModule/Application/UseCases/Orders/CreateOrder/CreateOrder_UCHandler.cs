using MediatR;
using Microsoft.Extensions.Logging;
using OrderingModule.Application.Messages;
using OrderingModule.Application.Ports;
using OrderingModule.Application.Repositories;
using OrderingModule.Application.Services;
using OrderingModule.Domain.Entities;
using OrderingModule.Domain.ValueObjects;

namespace OrderingModule.Application.UseCases.Orders.CreateOrder;

internal sealed class CreateOrder_UCHandler : IRequestHandler<CreateOrder_UCInput, CreateOrder_UCOutput>
{
    private readonly CheckoutPreparation _preparation;
    private readonly IOrderRepository _orders;
    private readonly IOrderingInventory _inventory;
    private readonly IOrderingPromotions _promotions;
    private readonly IOrderingCart _cart;
    private readonly IOrderingPaymentCreation _payments;
    private readonly IExecuteAtomically _transaction;
    private readonly TimeProvider _clock;
    private readonly ILogger<CreateOrder_UCHandler> _logger;

    public CreateOrder_UCHandler(CheckoutPreparation preparation, IOrderRepository orders,
        IOrderingInventory inventory, IOrderingPromotions promotions, IOrderingCart cart,
        IExecuteAtomically transaction, TimeProvider clock, ILogger<CreateOrder_UCHandler> logger,
        IOrderingPaymentCreation payments)
    {
        _preparation = preparation;
        _orders = orders;
        _inventory = inventory;
        _promotions = promotions;
        _cart = cart;
        _transaction = transaction;
        _clock = clock;
        _logger = logger;
        _payments = payments;
    }

    public async Task<CreateOrder_UCOutput> Handle(CreateOrder_UCInput input, CancellationToken cancellationToken)
    {
        await _payments.EnsureMethodAvailableAsync(input.TransactionMethodId, cancellationToken);
        // Tính lại toàn bộ từ provider; không tái dùng giá hoặc tổng tiền của lần preview.
        CheckoutQuote quote = await _preparation.PrepareAsync(input.CustomerId, input.Items, input.AddressId,
            input.VoucherCode, cancellationToken);
        Guid orderId = Guid.NewGuid();
        List<OrderItem> orderItems = quote.Items
            .Select(item => new OrderItem(orderId, item.ProductId, item.Price, item.Quantity)).ToList();
        Order order = Order.Create(orderId, input.CustomerId, orderItems, quote.ShippingFee,
            quote.DiscountAmount, quote.ShippingAddressSnapshot, _clock.GetUtcNow(), quote.ProductDiscountAmount);
        List<OrderingInventoryItem> inventoryItems = order.Items
            .Select(item => new OrderingInventoryItem(item.ProductId, item.Quantity)).ToList();
        bool inventoryAttempted = false;
        bool voucherAttempted = false;
        try
        {
            inventoryAttempted = true;
            await _inventory.ReserveAsync(order.Id, inventoryItems, cancellationToken);
            if (quote.VoucherId.HasValue)
            {
                voucherAttempted = true;
                await _promotions.UseAsync(quote.VoucherId.Value, order.Id, order.UserId,
                    order.TotalProductAmount, order.DiscountAmount, cancellationToken);
            }

            await _transaction.ExecuteAtomicallyAsync(async () =>
            {
                await _orders.AddAsync(order, cancellationToken);
                await _orders.SaveChangesAsync(cancellationToken);
                return order;
            }, cancellationToken);
        }
        catch
        {
            // Bù theo OrderId kể cả khi provider đã xử lý nhưng phản hồi thất bại.
            // TODO: Kiểm chứng outcome/compensation với provider thật tuần sau; transaction cục bộ
            // không bao phủ Inventory/Promotion và chưa đảm bảo phục hồi khi tiến trình dừng đột ngột.
            if (voucherAttempted)
            {
                try
                {
                    await _promotions.RestoreUsageAsync(order.Id, CancellationToken.None);
                }
                catch (Exception compensationError)
                {
                    _logger.LogError(compensationError, "Could not restore voucher usage for failed order {OrderId}.", order.Id);
                }
            }

            if (inventoryAttempted)
            {
                try
                {
                    await _inventory.ReleaseAsync(order.Id, CancellationToken.None);
                }
                catch (Exception compensationError)
                {
                    _logger.LogError(compensationError, "Could not release inventory for failed order {OrderId}.", order.Id);
                }
            }

            throw;
        }

        Guid? paymentId = null;
        string? paymentWarning = null;
        try
        {
            // Order must be committed before Payment validates its ownership and amount.
            paymentId = await _payments.CreateAsync(order.UserId, order.Id, input.TransactionMethodId, cancellationToken);
        }
        catch (Exception paymentError)
        {
            // Payment may have committed even if its response failed. Never compensate a committed order here.
            paymentWarning = ResponseMessage.CheckoutCreatedPaymentNotInitialized;
            _logger.LogError(paymentError, "Order {OrderId} exists but its initial payment could not be confirmed.", order.Id);
        }

        bool cartUpdated = true;
        string? warning = null;
        try
        {
            List<OrderingCartItem> purchasedItems = order.Items
                .Select(item => new OrderingCartItem(item.ProductId, item.Quantity)).ToList();
            await _cart.RemovePurchasedItemsAsync(order.UserId, purchasedItems, cancellationToken);
        }
        catch (Exception cartError)
        {
            // Đơn đã commit: không hoàn kho/voucher hoặc báo như thể đơn chưa được tạo.
            cartUpdated = false;
            warning = ResponseMessage.CheckoutCreatedCartNotUpdated;
            _logger.LogWarning(cartError, "Order {OrderId} was created but its cart could not be updated.", order.Id);
        }

        List<CreateOrderItemOutput> items = order.Items
            .Select(item => new CreateOrderItemOutput(item.ProductId, item.Price, item.Quantity)).ToList();
        return new CreateOrder_UCOutput(order.Id, order.Status.ToString(), items, order.ShippingAddressSnapshot,
            order.TotalProductAmount, order.ShippingFee, order.DiscountAmount, order.TotalAmount,
            order.CreatedAt, cartUpdated, warning, input.TransactionMethodId, paymentId,
            paymentId.HasValue, paymentWarning);
    }
}
