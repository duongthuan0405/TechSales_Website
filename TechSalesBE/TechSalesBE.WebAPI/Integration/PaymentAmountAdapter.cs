using PaymentRefundModule.Application.Ports;
using PaymentRefundModule.Domain.Enums;
using OrderingModule.Contracts;
using AfterSaleModule.Contracts;
using CommonModule.BusinessExceptions;
namespace TechSalesBE.WebAPI.Integration;
internal sealed class PaymentAmountAdapter : IPaymentAmountPort
{
    private readonly IOrderPaymentQuery _orders;
    private readonly IRepairPaymentQuery _repairs;
    public PaymentAmountAdapter(IOrderPaymentQuery orders, IRepairPaymentQuery repairs)
    {
        _orders = orders;
        _repairs = repairs;
    }
    public async Task<long> GetAmountAsync(PaymentType type, Guid refId, CancellationToken cancellationToken = default)
    {
        long? amount;
        if (type == PaymentType.ORDER)
        {
            amount = await _orders.GetAmountAsync(refId, cancellationToken);
        }
        else if (type == PaymentType.REPAIR)
        {
            amount = (await _repairs.GetAsync(refId, cancellationToken))?.Amount;
        }
        else
        {
            throw new ArgumentOutOfRangeException(nameof(type));
        }
        if (!amount.HasValue || amount.Value <= 0)
        {
            throw new BusinessException(BusinessExceptionCode.BAD_REQUEST, IntegrationMessage.PaymentAmountUnavailable);
        }
        return amount.Value;
    }
}
