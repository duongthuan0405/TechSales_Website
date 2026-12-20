using CommonModule.Presentation.ApiResponseModels;
using CommonModule.Presentation.Extensions;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PaymentRefundModule.Application.Services;
using PaymentRefundModule.Application.UseCases.GetMyRefunds;

namespace PaymentRefundModule.Presentation.Controllers;

[ApiController]
[Authorize]
[Route("api/refunds/my")]
public sealed class MyRefundController : ControllerBase
{
    private readonly ISender _sender;

    public MyRefundController(ISender sender) => _sender = sender;

    [HttpGet]
    public async Task<IActionResult> Get([FromQuery] Guid orderId, CancellationToken cancellationToken)
    {
        List<RefundDetails> refunds = await _sender.Send(new GetMyRefunds_UCInput(this.GetActorId(), orderId),
            cancellationToken);
        return Ok(new ApiSuccessResponse<List<RefundDetails>>(refunds));
    }
}
