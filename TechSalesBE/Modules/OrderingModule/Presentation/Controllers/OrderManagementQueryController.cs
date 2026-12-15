using CommonModule.Presentation.ApiResponseModels;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using OrderingModule.Application.Messages;
using OrderingModule.Application.UseCases.Orders.GetOrderByIdForManagement;
using OrderingModule.Application.UseCases.Orders.GetOrdersForManagement;
using OrderingModule.Presentation.Authorization;
using OrderingModule.Presentation.DTOs;
using OrderingModule.Application.UseCases.Orders.GetOrderSerialSuggestions;

namespace OrderingModule.Presentation.Controllers;

[ApiController]
[Authorize(Roles = RoleAccess.OrderManagers)]
[Route("api/orders/management")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class OrderManagementQueryController : ControllerBase
{
    private readonly ISender _sender;

    public OrderManagementQueryController(ISender sender)
    {
        _sender = sender;
    }

    [HttpGet]
    [ProducesResponseType(typeof(ApiSuccessResponse<GetOrdersForManagement_UCOutput>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> GetOrdersForManagement(
        [FromQuery] ManagementOrdersQuery query, CancellationToken cancellationToken)
    {
        GetOrdersForManagement_UCInput input = new GetOrdersForManagement_UCInput(
            query.OrderId, query.CustomerId, query.Status, query.From, query.To, query.PageNumber, query.PageSize);
        GetOrdersForManagement_UCOutput output = await _sender.Send(input, cancellationToken);
        ApiSuccessResponse<GetOrdersForManagement_UCOutput> response = new ApiSuccessResponse<GetOrdersForManagement_UCOutput>(
            output, ResponseMessage.OrdersRetrieved);
        return Ok(response);
    }

    [HttpGet("{orderId:guid}/serial-suggestions")]
    [ProducesResponseType(typeof(ApiSuccessResponse<GetOrderSerialSuggestions_UCOutput>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> GetOrderSerialSuggestions(Guid orderId, CancellationToken cancellationToken)
    {
        var output = await _sender.Send(new GetOrderSerialSuggestions_UCInput(orderId), cancellationToken);
        return Ok(new ApiSuccessResponse<GetOrderSerialSuggestions_UCOutput>(output, ResponseMessage.SerialSuggestionsRetrieved));
    }

    [HttpGet("{orderId:guid}")]
    [ProducesResponseType(typeof(ApiSuccessResponse<GetOrderByIdForManagement_UCOutput>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetOrderByIdForManagement(Guid orderId, CancellationToken cancellationToken)
    {
        GetOrderByIdForManagement_UCInput input = new GetOrderByIdForManagement_UCInput(orderId);
        GetOrderByIdForManagement_UCOutput output = await _sender.Send(input, cancellationToken);
        ApiSuccessResponse<GetOrderByIdForManagement_UCOutput> response = new ApiSuccessResponse<GetOrderByIdForManagement_UCOutput>(
            output, ResponseMessage.OrderRetrieved);
        return Ok(response);
    }
}
