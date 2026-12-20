using AfterSaleModule.Application.Messages;
using AfterSaleModule.Application.UseCases.CancelReturnTicket;
using AfterSaleModule.Application.UseCases.CompleteReturnTicket;
using AfterSaleModule.Presentation.DTOs;
using AfterSaleModule.Presentation.Authorization;
using CommonModule.Presentation.ApiResponseModels;
using CommonModule.Presentation.Extensions;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
namespace AfterSaleModule.Presentation.Controllers;
[ApiController]
[Route("api/after-sale/returns/management/{ticketId:guid}")]
[Authorize(Roles = RoleAccess.StaffAndAdministrators)]
[ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
[ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status401Unauthorized)]
[ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status403Forbidden)]
[ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
[ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status409Conflict)]
[ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status422UnprocessableEntity)]
public sealed class ReturnTicketClosureController : ControllerBase
{
    private readonly ISender _sender;
    public ReturnTicketClosureController(ISender sender)
    {
        _sender = sender;
    }
    [HttpPost("cancel")]
    [ProducesResponseType(typeof(ApiSuccessResponse<CancelReturnTicket_UCOutput>), StatusCodes.Status200OK)]
    public async Task<IActionResult> Cancel(Guid ticketId, CancelReturnTicketRequest request, CancellationToken cancellationToken)
    {
        CancelReturnTicket_UCOutput output = await _sender.Send(new CancelReturnTicket_UCInput(this.GetActorId(), ticketId,
            request.CancellationReason, request.AllItemsReturned), cancellationToken);
        return Ok(new ApiSuccessResponse<CancelReturnTicket_UCOutput>(output, ResponseMessage.ReturnTicketCancelled));
    }
    [HttpPost("complete")]
    [ProducesResponseType(typeof(ApiSuccessResponse<CompleteReturnTicket_UCOutput>), StatusCodes.Status200OK)]
    public async Task<IActionResult> Complete(Guid ticketId, CancellationToken cancellationToken)
    {
        CompleteReturnTicket_UCOutput output = await _sender.Send(new CompleteReturnTicket_UCInput(this.GetActorId(), ticketId), cancellationToken);
        return Ok(new ApiSuccessResponse<CompleteReturnTicket_UCOutput>(output, ResponseMessage.ReturnCompletionChecked));
    }
}
