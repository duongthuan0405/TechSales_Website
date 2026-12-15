using PaymentRefundModule.Application.Ports;
using AfterSaleModule.Contracts;
namespace TechSalesBE.WebAPI.Integration;
internal sealed class RepairOwnershipAdapter : IRepairOwnershipPort
{
    private readonly IRepairPaymentQuery _repairs;
    public RepairOwnershipAdapter(IRepairPaymentQuery repairs)
    {
        _repairs = repairs;
    }
    public async Task<bool> IsOwnedByCustomerAsync(Guid repairId, Guid customerId, CancellationToken cancellationToken = default)
    {
        var repair = await _repairs.GetAsync(repairId, cancellationToken);
        return repair != null && repair.CustomerId == customerId;
    }
}
