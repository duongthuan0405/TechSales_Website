using CommonModule.BusinessExceptions;
using OrderingModule.Application.Ports;

namespace TechSalesBE.WebAPI.Integration;

internal sealed class MockOrderingCartAdapter : IOrderingCart
{
    private readonly OrderingCheckoutMockData _data;

    public MockOrderingCartAdapter(OrderingCheckoutMockData data)
    {
        _data = data;
    }

    public Task RemovePurchasedItemsAsync(Guid customerId, List<OrderingCartItem> purchasedItems,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        // TODO: Ghép contract Cart; mô phỏng chỉ trừ số lượng đã mua, giữ mặt hàng/phần lượng còn lại.
        lock (_data.SyncRoot)
        {
            _data.CartUpdateCalls++;
            if (_data.FailCartUpdate)
            {
                throw new BusinessException(BusinessExceptionCode.CONFLICT, OrderingMockMessage.CartUpdateFailed);
            }

            foreach (OrderingCartItem item in purchasedItems)
            {
                (Guid CustomerId, Guid ProductId) key = (customerId, item.ProductId);
                if (_data.CartQuantities.TryGetValue(key, out int current))
                {
                    int remaining = Math.Max(0, current - item.Quantity);
                    if (remaining == 0)
                    {
                        _data.CartQuantities.Remove(key);
                    }
                    else
                    {
                        _data.CartQuantities[key] = remaining;
                    }
                }
            }

            return Task.CompletedTask;
        }
    }
}
