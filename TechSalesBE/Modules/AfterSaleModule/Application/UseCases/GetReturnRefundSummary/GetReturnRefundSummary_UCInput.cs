using MediatR;
namespace AfterSaleModule.Application.UseCases.GetReturnRefundSummary;
internal sealed record GetReturnRefundSummary_UCInput(Guid TicketId) : IRequest<GetReturnRefundSummary_UCOutput>;
