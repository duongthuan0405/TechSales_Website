using AfterSaleModule.Application.Messages;
using AfterSaleModule.Application.UseCases.LookupAfterSaleSerial;
using AfterSaleModule.Presentation.Authorization;
using CommonModule.Presentation.ApiResponseModels;
using CommonModule.Presentation.Extensions;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AfterSaleModule.Presentation.Controllers;

[ApiController]
[Route("api/after-sale/serials")]
[Authorize(Roles = RoleAccess.StaffAndAdministrators)]
public sealed class AfterSaleSerialController : ControllerBase
{
    private readonly ISender _sender;

    public AfterSaleSerialController(ISender sender)
    {
        _sender = sender;
    }

    [HttpGet("lookup")]
    public async Task<IActionResult> Lookup([FromQuery] string serialNumber,
        [FromQuery] Guid? productId, CancellationToken cancellationToken)
    {
        LookupAfterSaleSerial_UCInput input = new LookupAfterSaleSerial_UCInput(this.GetActorId(), serialNumber, productId);
        LookupAfterSaleSerial_UCOutput output = await _sender.Send(input, cancellationToken);
        return Ok(new ApiSuccessResponse<LookupAfterSaleSerial_UCOutput>(output, ResponseMessage.SerialLookupCompleted));
    }
}
