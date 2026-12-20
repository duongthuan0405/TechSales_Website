namespace AfterSaleModule.Contracts;

public interface IAfterSaleWorkCounts
{
    Task<AfterSaleWorkCounts> GetAsync(CancellationToken cancellationToken = default);
}

public sealed record AfterSaleWorkCounts(int ReturnChecking, int ReturnProcessing,
    int RepairChecking, int RepairInProgress, int RepairReadyForPickup);
