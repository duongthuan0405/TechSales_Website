using MediatR;

namespace PromotionModule.Application.UseCases.ProcessOrderVoucher;

internal sealed record ProcessOrderVoucher_UCInput(Guid OrderId, bool Restore, Guid VoucherId,
    Guid CustomerId, long ProductAmount, long DiscountAmount) : IRequest<ProcessOrderVoucher_UCOutput>;
