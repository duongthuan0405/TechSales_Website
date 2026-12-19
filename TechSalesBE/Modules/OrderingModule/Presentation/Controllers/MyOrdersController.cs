using CommonModule.Presentation.ApiResponseModels;
using CommonModule.Presentation.Extensions;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using OrderingModule.Application.Messages;
using OrderingModule.Application.UseCases.Orders.GetMyOrderById;
using OrderingModule.Application.UseCases.Orders.GetMyOrders;
using OrderingModule.Presentation.DTOs;
using OrderingModule.Application.UseCases.CancelMyOrder;
using OrderingModule.Presentation.Authorization;

namespace OrderingModule.Presentation.Controllers;

[ApiController]
[Authorize]
[Route("api/orders/my")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class MyOrdersController : ControllerBase
{
    private readonly ISender _sender;

    public MyOrdersController(ISender sender)
    {
        _sender = sender;
    }

    [HttpGet]
    [ProducesResponseType(typeof(ApiSuccessResponse<GetMyOrders_UCOutput>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetMyOrders([FromQuery] MyOrdersQuery query, CancellationToken cancellationToken)
    {
        GetMyOrders_UCInput input = new GetMyOrders_UCInput(
            this.GetActorId(), query.Status, query.PageNumber, query.PageSize);
        GetMyOrders_UCOutput output = await _sender.Send(input, cancellationToken);
        ApiSuccessResponse<GetMyOrders_UCOutput> response = new ApiSuccessResponse<GetMyOrders_UCOutput>(
            output, ResponseMessage.OrdersRetrieved);
        return Ok(response);
    }

    [HttpPost("{orderId:guid}/cancel")]
    [Authorize(Roles = RoleAccess.Customer)]
    [ProducesResponseType(typeof(ApiSuccessResponse<CancelMyOrder_UCOutput>), StatusCodes.Status200OK)]
    public async Task<IActionResult> CancelMyOrder(Guid orderId, CancellationToken cancellationToken)
    {
        CancelMyOrder_UCOutput output = await _sender.Send(
            new CancelMyOrder_UCInput(this.GetActorId(), orderId), cancellationToken);
        return Ok(new ApiSuccessResponse<CancelMyOrder_UCOutput>(output, ResponseMessage.OrderCancelled));
    }

    [HttpGet("{orderId:guid}")]
    [ProducesResponseType(typeof(ApiSuccessResponse<GetMyOrderById_UCOutput>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetMyOrderById(Guid orderId, CancellationToken cancellationToken)
    {
        GetMyOrderById_UCInput input = new GetMyOrderById_UCInput(this.GetActorId(), orderId);
        GetMyOrderById_UCOutput output = await _sender.Send(input, cancellationToken);
        ApiSuccessResponse<GetMyOrderById_UCOutput> response = new ApiSuccessResponse<GetMyOrderById_UCOutput>(
            output, ResponseMessage.OrderRetrieved);
        return Ok(response);
    }
}
