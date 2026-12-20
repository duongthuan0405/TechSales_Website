using AfterSaleModule.Application.Ports;
using AfterSaleModule.Application.Repositories;
using AfterSaleModule.Application.Services;
using AfterSaleModule.Application.Exceptions;
using AfterSaleModule.Domain.Entities;
using AfterSaleModule.Domain.Enums;
using AfterSaleModule.Domain.Rules;
using CommonModule.BusinessExceptions;
using CommonModule.Domain.Exceptions;
using MediatR;
using Microsoft.Extensions.Logging;
namespace AfterSaleModule.Application.UseCases.ProcessReturnInventory;
internal sealed class ProcessReturnInventory_UCHandler : IRequestHandler<ProcessReturnInventory_UCInput, ProcessReturnInventory_UCOutput>
{
    private readonly IReturnTicketRepository _tickets;
    private readonly IAfterSaleTicketTransaction _transaction;
    private readonly IReturnInventory _inventory;
    private readonly ILogger<ProcessReturnInventory_UCHandler> _logger;
    private readonly TimeProvider _clock;
    public ProcessReturnInventory_UCHandler(IReturnTicketRepository tickets, IAfterSaleTicketTransaction transaction, IReturnInventory inventory, ILogger<ProcessReturnInventory_UCHandler> logger, TimeProvider clock)
    {
        _tickets = tickets;
        _transaction = transaction;
        _inventory = inventory;
        _logger = logger;
        _clock = clock;
    }
    private async Task<ReturnTicket> LoadAsync(Guid id, CancellationToken cancellationToken)
    {
        ReturnTicket? ticket = await _tickets.GetByIdAsync(id, null, cancellationToken);
        if (ticket == null)
        {
            throw new BusinessException(BusinessExceptionCode.NOT_FOUND, BusinessExceptionMessage.ReturnTicketNotFound);
        }
        ReturnTicketLifecycleRules.EnsureProcessingOrCompleted(ticket.Status);
        return ticket;
    }
    public async Task<ProcessReturnInventory_UCOutput> Handle(ProcessReturnInventory_UCInput input, CancellationToken cancellationToken)
    {
        ReturnTicket ticket = await LoadAsync(input.TicketId, cancellationToken);
        List<Guid> ids = ReturnTicketLifecycleRules.InventoryItemIds(ticket.Items);
        List<ReturnInventoryItemResult> results = new List<ReturnInventoryItemResult>();
        foreach (Guid id in ids)
        {
            try
            {
                ReturnInventoryItemResult result = await _transaction.ExecuteAsync(input.TicketId, async () =>
                {
                    ReturnTicket current = await LoadAsync(input.TicketId, cancellationToken);
                    ReturnTicketItem item = current.Items.Single(item => item.Id == id);
                    ReturnTicketLifecycleRules.EnsureInventoryItem(item);
                    bool changed = !item.InventoryProcessedAt.HasValue;
                    if (changed)
                    {
                        await _inventory.ReceiveAsync(item.Id, item.ProductId, item.SerialNumber, item.StockDisposition!.Value.ToString(), cancellationToken);
                        // Record when AfterSale acknowledges success, including recovery of an older provider receipt.
                        DateTimeOffset now = _clock.GetUtcNow();
                        DateTimeOffset acknowledgedAt = new DateTimeOffset(now.UtcTicks - now.UtcTicks % TimeSpan.TicksPerMicrosecond, TimeSpan.Zero);
                        current.MarkInventoryProcessed(id, acknowledgedAt, input.ActorId);
                        await _tickets.SaveProgressAsync(current, cancellationToken);
                    }
                    return new ReturnInventoryItemResult(id, current.Items.Single(item => item.Id == id).InventoryProcessedAt, null, null, changed);
                }, cancellationToken);
                results.Add(result);
            }
            catch (OperationCanceledException) { throw; }
            catch (DomainException error) { results.Add(new ReturnInventoryItemResult(id, null, error.Code, error.Message)); }
            catch (BusinessException error) { results.Add(new ReturnInventoryItemResult(id, null, error.Code, error.Message)); }
            catch (Exception error)
            {
                _logger.LogError(error, "Return inventory processing failed for item {ItemId}", id);
                results.Add(new ReturnInventoryItemResult(id, null, BusinessExceptionMessage.ReturnInventoryRetryCode, BusinessExceptionMessage.ReturnInventoryRetry));
            }
        }
        return new ProcessReturnInventory_UCOutput(input.TicketId, results, results.Any(item => item.Changed));
    }
}
