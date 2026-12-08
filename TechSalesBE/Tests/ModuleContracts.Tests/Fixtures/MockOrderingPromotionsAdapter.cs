using CommonModule.BusinessExceptions;
using OrderingModule.Application.Ports;

namespace TechSalesBE.WebAPI.Integration;

internal sealed class MockOrderingPromotionsAdapter : IOrderingPromotions
{
    private readonly OrderingCheckoutMockData _data;

    public MockOrderingPromotionsAdapter(OrderingCheckoutMockData data)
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

    public Task UseAsync(Guid voucherId, Guid orderId, Guid customerId, long productAmount, long discountAmount,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (_data.SyncRoot)
        {
            _data.VoucherUseCalls++;
            if (_data.FailVoucherUse || voucherId == OrderingCheckoutMockData.FailingVoucherId)
            {
                throw new BusinessException(BusinessExceptionCode.CONFLICT, OrderingMockMessage.VoucherUseFailed);
            }

            if (_data.VoucherUses.ContainsKey(orderId))
            {
                return Task.CompletedTask;
            }

            OrderingVoucher? voucher = _data.Vouchers.Values.SingleOrDefault(item => item.Id == voucherId);
            // Mô phỏng provider từ chối khi lượt cuối đã được request khác lấy sau bước báo giá.
            if (voucher == null || voucher.RemainingUses <= 0)
            {
                throw new BusinessException(BusinessExceptionCode.CONFLICT, OrderingMockMessage.VoucherUseFailed);
            }

            _data.Vouchers[voucher.Code] = voucher with { RemainingUses = voucher.RemainingUses - 1 };
            _data.VoucherUses.Add(orderId, voucherId);
            return Task.CompletedTask;
        }
    }

    public Task RestoreUsageAsync(Guid orderId, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (_data.SyncRoot)
        {
            _data.VoucherRestoreCalls++;
            if (_data.FailVoucherRestore)
            {
                throw new BusinessException(BusinessExceptionCode.CONFLICT, OrderingMockMessage.VoucherRestoreFailed);
            }

            if (_data.VoucherUses.TryGetValue(orderId, out Guid voucherId))
            {
                OrderingVoucher voucher = _data.Vouchers.Values.Single(item => item.Id == voucherId);
                _data.Vouchers[voucher.Code] = voucher with { RemainingUses = voucher.RemainingUses + 1 };
                _data.VoucherUses.Remove(orderId);
            }

            return Task.CompletedTask;
        }
    }
}
