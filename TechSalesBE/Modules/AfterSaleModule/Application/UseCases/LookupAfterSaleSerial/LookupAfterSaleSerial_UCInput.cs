using MediatR;

namespace AfterSaleModule.Application.UseCases.LookupAfterSaleSerial;

public sealed record LookupAfterSaleSerial_UCInput(Guid ActorId, string SerialNumber, Guid? ProductId)
    : IRequest<LookupAfterSaleSerial_UCOutput>;
