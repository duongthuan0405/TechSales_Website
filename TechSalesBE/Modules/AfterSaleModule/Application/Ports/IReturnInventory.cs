namespace AfterSaleModule.Application.Ports;
public interface IReturnInventory
{
    Task<DateTimeOffset> ReceiveAsync(Guid operationId, Guid productId, string serial, string target, CancellationToken cancellationToken);
}
