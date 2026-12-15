using PromotionModule.Application.UseCases.ProcessOrderVoucher;

namespace PromotionModule.Application.Services;

internal interface IOrderVoucherStore
{
    Task ExecuteAsync(ProcessOrderVoucher_UCInput input, CancellationToken cancellationToken);
}
