using MediatR;
using OrderingModule.Application.Repositories;

namespace OrderingModule.Application.UseCases.Orders.GetReturnPricing;

internal sealed class GetReturnPricing_UCHandler : IRequestHandler<GetReturnPricing_UCInput, GetReturnPricing_UCOutput>
{
    private readonly IOrderReturnPricingReader _reader;

    public GetReturnPricing_UCHandler(IOrderReturnPricingReader reader)
    {
        _reader = reader;
    }

    public async Task<GetReturnPricing_UCOutput> Handle(GetReturnPricing_UCInput input, CancellationToken cancellationToken)
    {
        return new GetReturnPricing_UCOutput(await _reader.GetAsync(input.OrderId, cancellationToken));
    }
}
