using CommonModule.BusinessExceptions;
using ShippingModule.Application.Repositories;
using ShippingModule.Contracts;

namespace ShippingModule.Infrastructure.Services;

internal sealed class ShippingCheckout : IShippingCheckout
{
    private readonly IShippingAddressRepository _addresses;
    private readonly IShippingFeeRepository _fees;

    public ShippingCheckout(IShippingAddressRepository addresses, IShippingFeeRepository fees)
    {
        _addresses = addresses;
        _fees = fees;
    }

    public async Task<ShippingCheckoutSnapshot?> GetAsync(Guid customerId, Guid addressId, CancellationToken cancellationToken = default)
    {
        var address = await _addresses.GetActiveAsync(addressId, cancellationToken);
        if (address == null || address.UserId != customerId)
        {
            return null;
        }

        var fee = await _fees.GetByProvinceAsync(address.Ward.Province.Code, cancellationToken);
        if (fee == null)
        {
            throw new BusinessException(BusinessExceptionCode.NOT_FOUND, ShippingModule.Application.Exceptions.CheckoutMessage.MissingFee);
        }

        string snapshot = string.Join(", ", address.Detail, address.Ward.Name ?? address.Ward.Code,
            address.Ward.Province.Name ?? address.Ward.Province.Code);
        return new ShippingCheckoutSnapshot(address.Id, address.UserId, snapshot, fee.Fee);
    }
}
