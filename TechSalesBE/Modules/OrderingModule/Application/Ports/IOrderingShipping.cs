namespace OrderingModule.Application.Ports;

public interface IOrderingShipping
{
    Task<OrderingShippingQuote?> GetQuoteAsync(Guid customerId, Guid addressId, CancellationToken cancellationToken);
}

public sealed record OrderingShippingQuote(Guid AddressId, Guid OwnerId, string AddressSnapshot, long Fee);
