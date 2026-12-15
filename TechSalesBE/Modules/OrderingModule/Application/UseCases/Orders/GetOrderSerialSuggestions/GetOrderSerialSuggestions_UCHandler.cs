using CommonModule.BusinessExceptions;
using MediatR;
using OrderingModule.Application.Exceptions;
using OrderingModule.Application.Ports;
using OrderingModule.Application.Repositories;
using OrderingModule.Domain.Rules;

namespace OrderingModule.Application.UseCases.Orders.GetOrderSerialSuggestions;

internal sealed class GetOrderSerialSuggestions_UCHandler : IRequestHandler<GetOrderSerialSuggestions_UCInput, GetOrderSerialSuggestions_UCOutput>
{
    private readonly IOrderRepository _orders;
    private readonly IOrderSerialSuggestions _suggestions;

    public GetOrderSerialSuggestions_UCHandler(IOrderRepository orders, IOrderSerialSuggestions suggestions)
    {
        _orders = orders;
        _suggestions = suggestions;
    }

    public async Task<GetOrderSerialSuggestions_UCOutput> Handle(GetOrderSerialSuggestions_UCInput input, CancellationToken cancellationToken)
    {
        var order = await _orders.GetByIdAsync(input.OrderId, cancellationToken);
        if (order == null)
        {
            throw new BusinessException(BusinessExceptionCode.NOT_FOUND, BusinessExceptionMessage.OrderNotFound);
        }
        OrderLifecycleRules.EnsureCanSuggestSerials(order.Status);
        List<OrderingInventoryItem> items = order.Items.Select(item => new OrderingInventoryItem(item.ProductId, item.Quantity)).ToList();
        List<OrderingProductSerial> units = await _suggestions.SuggestAsync(items, cancellationToken);
        return new GetOrderSerialSuggestions_UCOutput(order.Id, units);
    }
}
