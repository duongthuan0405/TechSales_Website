using MediatR;

namespace OrderingModule.Application.UseCases.Orders.GetOrderSerialSuggestions;

internal sealed record GetOrderSerialSuggestions_UCInput(Guid OrderId) : IRequest<GetOrderSerialSuggestions_UCOutput>;
