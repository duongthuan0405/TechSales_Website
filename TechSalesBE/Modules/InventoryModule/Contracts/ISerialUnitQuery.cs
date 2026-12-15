namespace InventoryModule.Contracts;

public interface ISerialUnitQuery
{
    Task<List<SerialUnitSnapshot>> GetAsync(string serialNumber, Guid? productId,
        CancellationToken cancellationToken = default);
}

public sealed record SerialUnitSnapshot(Guid ProductId, string SerialNumber, string Status);
