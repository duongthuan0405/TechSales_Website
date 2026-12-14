using AfterSaleModule.Application.Messages;
using AfterSaleModule.Application.UseCases.ProcessReturnInventory;
using AfterSaleModule.Application.UseCases.DeliverRejectedReturnItems;
using AfterSaleModule.Presentation.Authorization;
using CommonModule.Presentation.ApiResponseModels;
using CommonModule.Presentation.Extensions;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Http;
using AfterSaleModule.Presentation.DTOs;
namespace AfterSaleModule.Presentation.Controllers;
[ApiController]
[Route("api/after-sale/returns/management/{ticketId:guid}")]
[Authorize(Roles = RoleAccess.StaffAndAdministrators)]
[ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
[ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status401Unauthorized)]
[ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status403Forbidden)]
[ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
[ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status422UnprocessableEntity)]
public sealed class ReturnTicketProgressController : ControllerBase
{
    private readonly ISender _sender;
    public ReturnTicketProgressController(ISender sender) { _sender = sender; }
    [HttpPost("inventory")]
    [ProducesResponseType(typeof(ApiSuccessResponse<ProcessReturnInventory_UCOutput>), StatusCodes.Status200OK)]
    public async Task<IActionResult> ProcessInventory(Guid ticketId, CancellationToken cancellationToken)
    {
        ProcessReturnInventory_UCOutput output = await _sender.Send(new ProcessReturnInventory_UCInput(this.GetActorId(), ticketId), cancellationToken);
        return Ok(new ApiSuccessResponse<ProcessReturnInventory_UCOutput>(output, ResponseMessage.ReturnInventoryProcessed));
    }
    [HttpPost("deliver-rejected")]
    [ProducesResponseType(typeof(ApiSuccessResponse<DeliverRejectedReturnItems_UCOutput>), StatusCodes.Status200OK)]
    public async Task<IActionResult> DeliverRejected(Guid ticketId, DeliverRejectedRequest request, CancellationToken cancellationToken)
    {
        DeliverRejectedReturnItems_UCOutput output = await _sender.Send(new DeliverRejectedReturnItems_UCInput(this.GetActorId(), ticketId, request.ItemIds!), cancellationToken);
        return Ok(new ApiSuccessResponse<DeliverRejectedReturnItems_UCOutput>(output, ResponseMessage.ReturnItemsDelivered));
    }
}
