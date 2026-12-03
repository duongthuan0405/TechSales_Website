using OrderingModule.Application.Ports;

namespace TechSalesBE.WebAPI.Integration;

internal sealed class OrderingPromotionsAdapter : IOrderingPromotions
{
    private readonly OrderingCheckoutMockData _data;

    public OrderingPromotionsAdapter(OrderingCheckoutMockData data)
    {
        _data = data;
    }

    public Task<OrderingVoucher?> GetVoucherAsync(string code, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        // TODO: Ghép contract Promotion; rule của Order vẫn nằm trong Domain/Rules.
        lock (_data.SyncRoot)
        {
            _data.Vouchers.TryGetValue(code, out OrderingVoucher? voucher);
            return Task.FromResult(voucher);
        }
    }
}
