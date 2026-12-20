using OrderingModule.Contracts;
using AfterSaleModule.Contracts;
using PaymentRefundModule.Application.Ports;
using PaymentRefundModule.Domain.Enums;

namespace TechSalesBE.WebAPI.Integration;

internal sealed class ManagedPaymentReferenceSourceAdapter : IManagedPaymentReferenceSource
{
    private readonly IOrderManagementPaymentQuery _orders;
    private readonly IRepairPaymentQuery _repairs;
    public ManagedPaymentReferenceSourceAdapter(IOrderManagementPaymentQuery orders, IRepairPaymentQuery repairs)
    {
        _orders = orders;
        _repairs = repairs;
    }
    public async Task<ManagedPaymentReferenceSource?> GetAsync(PaymentType type, Guid refId, CancellationToken cancellationToken = default)
    {
        if (type == PaymentType.REPAIR)
        {
            RepairPaymentSnapshot? repair = await _repairs.GetAsync(refId, cancellationToken);
            if (repair == null)
            {
                return null;
            }
            return new ManagedPaymentReferenceSource(refId, repair.CustomerId, repair.Amount, false);
        }
        if (type == PaymentType.ORDER)
        {
            ManagedOrderPaymentSnapshot? order = await _orders.GetAsync(refId, cancellationToken);
            if (order == null)
            {
                return null;
            }
            return new ManagedPaymentReferenceSource(order.OrderId, order.CustomerId, order.Amount, order.IsCancelled);
        }
        throw new ArgumentOutOfRangeException(nameof(type));
    }
}
