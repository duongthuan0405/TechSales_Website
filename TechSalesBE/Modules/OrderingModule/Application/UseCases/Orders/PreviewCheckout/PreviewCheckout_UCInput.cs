using MediatR;
using OrderingModule.Domain.ValueObjects;

namespace OrderingModule.Application.UseCases.Orders.PreviewCheckout;

internal sealed record PreviewCheckout_UCInput(Guid CustomerId, List<CheckoutRequestedItem>? Items,
    Guid AddressId, string? VoucherCode) : IRequest<PreviewCheckout_UCOutput>;
