namespace AfterSaleModule.Contracts;

public interface IReturnRefundCandidates
{
    Task<List<Guid>> GetIdsAsync(int offset, int limit, CancellationToken cancellationToken = default);
}
