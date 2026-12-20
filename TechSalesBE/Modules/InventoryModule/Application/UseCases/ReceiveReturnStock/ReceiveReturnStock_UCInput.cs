using MediatR;
namespace InventoryModule.Application.UseCases.ReceiveReturnStock;
internal sealed record ReceiveReturnStock_UCInput(Guid OperationId, Guid ProductId, string SerialNumber, string TargetStatus) : IRequest<ReceiveReturnStock_UCOutput>;
