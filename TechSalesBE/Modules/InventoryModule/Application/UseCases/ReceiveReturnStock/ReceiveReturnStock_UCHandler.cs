using MediatR;
using InventoryModule.Application.Services;
using InventoryModule.Domain.Rules;
using CommonModule.BusinessExceptions;
using CommonModule.Domain.Exceptions;
namespace InventoryModule.Application.UseCases.ReceiveReturnStock;
internal sealed class ReceiveReturnStock_UCHandler : IRequestHandler<ReceiveReturnStock_UCInput, ReceiveReturnStock_UCOutput>
{
    private readonly IReturnStockStore _store;
    public ReceiveReturnStock_UCHandler(IReturnStockStore store) { _store = store; }
    public async Task<ReceiveReturnStock_UCOutput> Handle(ReceiveReturnStock_UCInput input, CancellationToken cancellationToken)
    {
        try
        {
            return new ReceiveReturnStock_UCOutput(await _store.ReceiveAsync(input.OperationId, input.ProductId, input.SerialNumber, input.TargetStatus, cancellationToken));
        }
        catch (DomainException error) when (error.Code == ReturnStockRules.ConflictCode)
        {
            throw new BusinessException(BusinessExceptionCode.CONFLICT, error.Message);
        }
    }
}
