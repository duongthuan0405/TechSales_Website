using CommonModule.Presentation.ApiResponseModels;
using CommonModule.Presentation.Extensions;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PaymentRefundModule.Application.UseCases.ConfirmCancellationRefund;
using PaymentRefundModule.Application.UseCases.GetRefundsForStaff;
using PaymentRefundModule.Presentation.Authorization;

namespace PaymentRefundModule.Presentation.Controllers;

[ApiController]
[Authorize(Roles = RoleAccess.PaymentManagement)]
[Route("api/admin/refunds")]
public sealed class AdminRefundController : ControllerBase
{
    private readonly ISender _sender;
    public AdminRefundController(ISender sender)
    {
        _sender = sender;
    }

    [HttpGet]
    public async Task<IActionResult> GetRefunds([FromQuery] int pageNumber = 1, [FromQuery] int pageSize = 20,
        [FromQuery] Guid? orderId = null, [FromQuery] string? status = null, CancellationToken cancellationToken = default)
    {
        GetRefundsForStaff_UCOutput result = await _sender.Send(
            new GetRefundsForStaff_UCInput(pageNumber, pageSize, orderId, status), cancellationToken);
        return Ok(new ApiSuccessResponse<GetRefundsForStaff_UCOutput>(result));
    }

    [HttpPost("{id:guid}/confirm-manual")]
    public async Task<IActionResult> ConfirmManual(Guid id, [FromBody] ConfirmManualRefundDto input,
        CancellationToken cancellationToken)
    {
        ConfirmCancellationRefund_UCOutput result = await _sender.Send(
            new ConfirmCancellationRefund_UCInput(id, this.GetActorId(), input.Reference), cancellationToken);
        return Ok(new ApiSuccessResponse<ConfirmCancellationRefund_UCOutput>(result));
    }
}

public sealed record ConfirmManualRefundDto(string Reference);
