namespace AfterSaleModule.Application.Services;

internal interface IAfterSaleTicketTransaction
{
    Task<T> ExecuteAsync<T>(Guid ticketId, Func<Task<T>> action, CancellationToken cancellationToken);
    Task<T> ExecuteRepairAsync<T>(Guid repairTicketId, Func<Task<T>> action, CancellationToken cancellationToken);
    void EnsureLocked(Guid ticketId);
    void EnsureRepairLocked(Guid repairTicketId);
}
