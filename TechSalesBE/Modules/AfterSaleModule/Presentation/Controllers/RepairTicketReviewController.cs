using AfterSaleModule.Application.Messages;
using AfterSaleModule.Application.UseCases.ReviewRepairItem;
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
public sealed class RepairTicketReviewController : ControllerBase
{
    private readonly ISender _sender;

    public RepairTicketReviewController(ISender sender)
    {
        _sender = sender;
    }

    [HttpPut("{ticketId:guid}/items/{itemId:guid}/review")]
    [ProducesResponseType(typeof(ApiSuccessResponse<ReviewRepairItem_UCOutput>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Review(Guid ticketId, Guid itemId,
        [FromBody] ReviewRepairItemRequest request, CancellationToken cancellationToken)
    {
        ReviewRepairItem_UCInput input = new ReviewRepairItem_UCInput(this.GetActorId(), ticketId,
            itemId, request.RepairType, request.CheckingResult, request.SolutionDescription,
            request.TotalAmount);
        ReviewRepairItem_UCOutput output = await _sender.Send(input, cancellationToken);
        return Ok(new ApiSuccessResponse<ReviewRepairItem_UCOutput>(output,
            ResponseMessage.RepairItemReviewed));
    }
}
