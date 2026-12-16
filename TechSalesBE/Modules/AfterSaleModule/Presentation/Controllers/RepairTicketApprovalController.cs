using AfterSaleModule.Application.Messages;
using AfterSaleModule.Application.UseCases.ApproveRepairQuote;
using AfterSaleModule.Presentation.Authorization;
using CommonModule.Presentation.ApiResponseModels;
using CommonModule.Presentation.Extensions;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace AfterSaleModule.Presentation.Controllers;

[ApiController]
[Route("api/after-sale/repairs/management")]
[Authorize(Roles = RoleAccess.StaffAndAdministrators)]
public sealed class RepairTicketApprovalController : ControllerBase
{
    private readonly ISender _sender;

    public RepairTicketApprovalController(ISender sender)
    {
        _sender = sender;
    }

    [HttpPut("{ticketId:guid}/items/{itemId:guid}/approve-quote")]
    [ProducesResponseType(typeof(ApiSuccessResponse<ApproveRepairQuote_UCOutput>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Approve(Guid ticketId, Guid itemId, CancellationToken cancellationToken)
    {
        ApproveRepairQuote_UCInput input = new ApproveRepairQuote_UCInput(
            this.GetActorId(), ticketId, itemId);
        ApproveRepairQuote_UCOutput output = await _sender.Send(input, cancellationToken);
        return Ok(new ApiSuccessResponse<ApproveRepairQuote_UCOutput>(output,
            ResponseMessage.RepairQuoteApproved));
    }
}
