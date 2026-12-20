using MediatR;
namespace PaymentRefundModule.Application.UseCases.GetRefundsForStaff;

internal sealed record GetRefundsForStaff_UCInput(int PageNumber, int PageSize, Guid? OrderId, string? Status) : IRequest<GetRefundsForStaff_UCOutput>;
