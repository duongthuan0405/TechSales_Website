using MediatR;

namespace OrderingModule.Application.UseCases.Orders.GetSerialSales;

internal sealed record GetSerialSales_UCInput(string SerialNumber, Guid? ProductId) : IRequest<GetSerialSales_UCOutput>;
