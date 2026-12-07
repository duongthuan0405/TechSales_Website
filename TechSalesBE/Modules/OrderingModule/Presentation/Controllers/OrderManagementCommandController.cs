using CommonModule.Presentation.ApiResponseModels;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using OrderingModule.Application.Messages;
using OrderingModule.Application.UseCases.CancelOrderForManagement;
using OrderingModule.Presentation.Authorization;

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

    [HttpPost("{orderId:guid}/cancel")]
    [ProducesResponseType(typeof(ApiSuccessResponse<CancelOrderForManagement_UCOutput>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> CancelOrderForManagement(Guid orderId, CancellationToken cancellationToken)
    {
        CancelOrderForManagement_UCInput input = new CancelOrderForManagement_UCInput(orderId);
        CancelOrderForManagement_UCOutput output = await _sender.Send(input, cancellationToken);
        ApiSuccessResponse<CancelOrderForManagement_UCOutput> response = new ApiSuccessResponse<CancelOrderForManagement_UCOutput>(
            output, ResponseMessage.OrderCancelled);
        return Ok(response);
    }
}
