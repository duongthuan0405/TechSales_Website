using AfterSaleModule.Domain.ValueObjects;

namespace AfterSaleModule.Application.Services;

// Shared by Return and Repair intake: locks the same normalized serial keys until commit/rollback.
internal interface IAfterSaleIntakeTransaction
{
    Task<T> ExecuteAsync<T>(List<AfterSaleSerialKey> keys, Func<Task<T>> action, CancellationToken cancellationToken);
}
