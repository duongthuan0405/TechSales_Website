using MediatR;
using PromotionModule.Application.Services;

namespace PromotionModule.Application.UseCases.ProcessOrderVoucher;

internal sealed class ProcessOrderVoucher_UCHandler : IRequestHandler<ProcessOrderVoucher_UCInput, ProcessOrderVoucher_UCOutput>
{
    private readonly IOrderVoucherStore _store;

    public ProcessOrderVoucher_UCHandler(IOrderVoucherStore store)
    {
        _store = store;
    }

    public async Task<ProcessOrderVoucher_UCOutput> Handle(ProcessOrderVoucher_UCInput input, CancellationToken cancellationToken)
    {
        await _store.ExecuteAsync(input, cancellationToken);
        return new ProcessOrderVoucher_UCOutput();
    }
}
