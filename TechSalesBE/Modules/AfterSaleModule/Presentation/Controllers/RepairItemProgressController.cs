using AfterSaleModule.Application.Messages;
using AfterSaleModule.Application.UseCases.FinishRepairItem;
using AfterSaleModule.Application.UseCases.StartRepairItem;
using AfterSaleModule.Application.UseCases.DeliverRepairItems;
using AfterSaleModule.Application.UseCases.CancelRepairItem;
using AfterSaleModule.Application.UseCases.DeliverCancelledRepairItems;
using AfterSaleModule.Presentation.Authorization;
using AfterSaleModule.Presentation.DTOs;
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
public sealed class RepairItemProgressController : ControllerBase
{
    private readonly ISender _sender;

    public RepairItemProgressController(ISender sender)
    {
        _sender = sender;
    }

    [HttpPut("{ticketId:guid}/items/{itemId:guid}/start")]
    [ProducesResponseType(typeof(ApiSuccessResponse<StartRepairItem_UCOutput>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Start(Guid ticketId, Guid itemId, CancellationToken cancellationToken)
    {
        StartRepairItem_UCInput input = new StartRepairItem_UCInput(
            this.GetActorId(), ticketId, itemId);
        StartRepairItem_UCOutput output = await _sender.Send(input, cancellationToken);
        return Ok(new ApiSuccessResponse<StartRepairItem_UCOutput>(output,
            ResponseMessage.RepairItemStarted));
    }

    [HttpPut("{ticketId:guid}/items/{itemId:guid}/finish")]
    [ProducesResponseType(typeof(ApiSuccessResponse<FinishRepairItem_UCOutput>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Finish(Guid ticketId, Guid itemId,
        [FromBody] FinishRepairItemRequest request, CancellationToken cancellationToken)
    {
        FinishRepairItem_UCInput input = new FinishRepairItem_UCInput(this.GetActorId(),
            ticketId, itemId, request.SolutionDescription);
        FinishRepairItem_UCOutput output = await _sender.Send(input, cancellationToken);
        return Ok(new ApiSuccessResponse<FinishRepairItem_UCOutput>(output,
            ResponseMessage.RepairItemFinished));
    }

    [HttpPost("{ticketId:guid}/items/deliver")]
    [ProducesResponseType(typeof(ApiSuccessResponse<DeliverRepairItems_UCOutput>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Deliver(Guid ticketId,
        [FromBody] DeliverRepairItemsRequest request, CancellationToken cancellationToken)
    {
        DeliverRepairItems_UCInput input = new DeliverRepairItems_UCInput(
            this.GetActorId(), ticketId, request.RepairTicketItemIds);
        DeliverRepairItems_UCOutput output = await _sender.Send(input, cancellationToken);
        return Ok(new ApiSuccessResponse<DeliverRepairItems_UCOutput>(output,
            ResponseMessage.RepairItemsDelivered));
    }

    [HttpPut("{ticketId:guid}/items/{itemId:guid}/cancel")]
    [ProducesResponseType(typeof(ApiSuccessResponse<CancelRepairItem_UCOutput>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Cancel(Guid ticketId, Guid itemId,
        [FromBody] CancelRepairItemRequest request, CancellationToken cancellationToken)
    {
        CancelRepairItem_UCInput input = new CancelRepairItem_UCInput(this.GetActorId(),
            ticketId, itemId, request.CancellationReason, request.ReturnedToCustomer);
        CancelRepairItem_UCOutput output = await _sender.Send(input, cancellationToken);
        return Ok(new ApiSuccessResponse<CancelRepairItem_UCOutput>(output,
            ResponseMessage.RepairItemCancelled));
    }

    [HttpPost("{ticketId:guid}/items/deliver-cancelled")]
    [ProducesResponseType(typeof(ApiSuccessResponse<DeliverCancelledRepairItems_UCOutput>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> DeliverCancelled(Guid ticketId,
        [FromBody] DeliverCancelledRepairItemsRequest request, CancellationToken cancellationToken)
    {
        DeliverCancelledRepairItems_UCInput input = new DeliverCancelledRepairItems_UCInput(
            this.GetActorId(), ticketId, request.RepairTicketItemIds);
        DeliverCancelledRepairItems_UCOutput output = await _sender.Send(input, cancellationToken);
        return Ok(new ApiSuccessResponse<DeliverCancelledRepairItems_UCOutput>(output,
            ResponseMessage.CancelledRepairItemsDelivered));
    }
}
