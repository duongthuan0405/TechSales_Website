using AfterSaleModule.Contracts;
using OrderingModule.Contracts;
using PaymentRefundModule.Application.Ports;
using PaymentRefundModule.Domain.Enums;

namespace TechSalesBE.WebAPI.Integration;

internal sealed class PaymentReferenceAdapter : IPaymentReferenceQuery
{
    private readonly IOrderPaymentQuery _orders;
    private readonly IRepairPaymentQuery _repairs;

    public PaymentReferenceAdapter(IOrderPaymentQuery orders, IRepairPaymentQuery repairs)
    {
        _orders = orders;
        _repairs = repairs;
    }

    public async Task<PaymentReferenceSnapshot?> GetAsync(PaymentType type, Guid refId, Guid customerId,
        CancellationToken cancellationToken = default)
    {
        if (type == PaymentType.ORDER)
        {
            OrderPaymentQueryResult result = await _orders.CheckAsync(refId, customerId, cancellationToken);
            if (result.Status == OrderPaymentQueryStatus.NotFound)
            {
                return null;
            }
            if (result.Status == OrderPaymentQueryStatus.NotOwned)
            {
                return new PaymentReferenceSnapshot(false, false, null);
            }
            if (result.Order == null)
            {
                throw new InvalidOperationException("Order payment query returned no snapshot for an existing order.");
            }
            return new PaymentReferenceSnapshot(true, result.Order.State == OrderPaymentState.Cancelled,
                result.Order.TotalAmount);
        }
        if (type == PaymentType.REPAIR)
        {
            RepairPaymentSnapshot? repair = await _repairs.GetAsync(refId, cancellationToken);
            if (repair == null)
            {
                return null;
            }
            if (repair.CustomerId != customerId)
            {
                return new PaymentReferenceSnapshot(false, false, null);
            }
            return new PaymentReferenceSnapshot(true, false, repair.Amount);
        }
        throw new ArgumentOutOfRangeException(nameof(type));
    }
}
