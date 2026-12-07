using OrderingModule.Domain.Enums;

namespace OrderingModule.Application.UseCases.Orders.CheckOrderPayment;

internal sealed record CheckOrderPayment_UCOutput(
    OrderPaymentLookupOutcome Outcome, Guid? OrderId = null, Guid? CustomerId = null,
    long? TotalAmount = null, OrderStatus? Status = null);

internal enum OrderPaymentLookupOutcome
{
    NotFound,
    NotOwned,
    Found
}
