using InventoryModule.Contracts;
using InventoryModule.Application.UseCases.ReceiveReturnStock;
using MediatR;
namespace InventoryModule.Application.Services;
internal sealed class ReturnInventory : IReturnInventory
{
    private readonly ISender _sender;
    public ReturnInventory(ISender sender) { _sender = sender; }
    public async Task<ReturnInventoryReceipt> ReceiveAsync(Guid operationId, Guid productId, string serialNumber, string targetStatus, CancellationToken cancellationToken = default)
    {
        ReceiveReturnStock_UCOutput output = await _sender.Send(new ReceiveReturnStock_UCInput(operationId, productId, serialNumber, targetStatus), cancellationToken);
        return new ReturnInventoryReceipt(output.Receipt.OperationId, output.Receipt.ProductId, output.Receipt.SerialNumber, output.Receipt.TargetStatus, output.Receipt.ProcessedAt);
    }
}
