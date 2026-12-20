using CommonModule.Presentation.ApiResponseModels;
using CommonModule.Presentation.Extensions;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using OrderingModule.Application.Messages;
using OrderingModule.Application.UseCases.CancelOrderForManagement;
using OrderingModule.Presentation.Authorization;
using OrderingModule.Presentation.DTOs;
using OrderingModule.Application.Ports;
using OrderingModule.Application.UseCases.ApproveOrder;
using OrderingModule.Application.UseCases.ShipOrder;
using OrderingModule.Application.UseCases.DeliverOrder;

namespace OrderingModule.Presentation.Controllers;

[ApiController]
[Authorize(Roles = RoleAccess.OrderManagers)]
[Route("api/orders/management")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class OrderManagementCommandController : ControllerBase
{
    private readonly ISender _sender;

    public OrderManagementCommandController(ISender sender)
    {
        _sender = sender;
    }

    [HttpPost("{orderId:guid}/approve")]
    [ProducesResponseType(typeof(ApiSuccessResponse<ApproveOrder_UCOutput>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> ApproveOrder(Guid orderId, [FromBody] ApproveOrderRequest request, CancellationToken cancellationToken)
    {
        List<OrderingProductSerial> units = new List<OrderingProductSerial>();
        if (request.Units != null)
        {
            foreach (ApproveOrderUnitRequest? unit in request.Units)
            {
                if (unit == null)
                {
                    units.Add(null!);
                }
                else
                {
                    units.Add(new OrderingProductSerial(unit.ProductId, unit.SerialNumber!));
                }
            }
        }
        ApproveOrder_UCOutput output = await _sender.Send(new ApproveOrder_UCInput(orderId, units, this.GetActorId()), cancellationToken);
        return Ok(new ApiSuccessResponse<ApproveOrder_UCOutput>(output, ResponseMessage.ApprovedWithSerials));
    }

    [HttpPost("{orderId:guid}/ship")]
    [ProducesResponseType(typeof(ApiSuccessResponse<ShipOrder_UCOutput>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> ShipOrder(Guid orderId,
        [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] ShipOrderRequest? request,
        CancellationToken cancellationToken)
    {
        ShipOrder_UCOutput output = await _sender.Send(new ShipOrder_UCInput(orderId, this.GetActorId(),
            request?.ShippingNote), cancellationToken);
        return Ok(new ApiSuccessResponse<ShipOrder_UCOutput>(output, ResponseMessage.OrderShipping));
    }

    [HttpPost("{orderId:guid}/deliver")]
    [ProducesResponseType(typeof(ApiSuccessResponse<DeliverOrder_UCOutput>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> DeliverOrder(Guid orderId, CancellationToken cancellationToken)
    {
        DeliverOrder_UCOutput output = await _sender.Send(new DeliverOrder_UCInput(orderId, this.GetActorId()), cancellationToken);
        return Ok(new ApiSuccessResponse<DeliverOrder_UCOutput>(output, ResponseMessage.OrderDelivered));
    }

    [HttpPost("{orderId:guid}/cancel")]
    [ProducesResponseType(typeof(ApiSuccessResponse<CancelOrderForManagement_UCOutput>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> CancelOrderForManagement(Guid orderId, CancellationToken cancellationToken)
    {
        CancelOrderForManagement_UCInput input = new CancelOrderForManagement_UCInput(orderId, this.GetActorId());
        CancelOrderForManagement_UCOutput output = await _sender.Send(input, cancellationToken);
        ApiSuccessResponse<CancelOrderForManagement_UCOutput> response = new ApiSuccessResponse<CancelOrderForManagement_UCOutput>(
            output, ResponseMessage.OrderCancelled);
        return Ok(response);
    }
}
