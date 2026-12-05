using MediatR;
using OrderingModule.Domain.ValueObjects;

namespace OrderingModule.Application.UseCases.Orders.CreateOrder;

internal sealed record CreateOrder_UCInput(Guid CustomerId, List<CheckoutRequestedItem>? Items,
    Guid AddressId, string? VoucherCode) : IRequest<CreateOrder_UCOutput>;
