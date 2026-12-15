using AfterSaleModule.Application.Messages;
using AfterSaleModule.Application.UseCases.ReviewReturnTicket;
using AfterSaleModule.Domain.ValueObjects;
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
[Route("api/after-sale/returns/management")]
[Authorize(Roles = RoleAccess.StaffAndAdministrators)]
public sealed class ReturnTicketReviewController : ControllerBase
{
    private readonly ISender _sender;

    public ReturnTicketReviewController(ISender sender)
    {
        _sender = sender;
    }

    [HttpPut("{ticketId:guid}/review")]
    [ProducesResponseType(typeof(ApiSuccessResponse<ReviewReturnTicket_UCOutput>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Review(Guid ticketId, [FromBody] ReviewReturnTicketRequest request, CancellationToken cancellationToken)
    {
        List<ReturnReviewRequestItem> items = new List<ReturnReviewRequestItem>();
        if (request.Items != null)
        {
            foreach (ReviewReturnItemRequest? item in request.Items)
            {
                if (item == null)
                {
                    items.Add(null!);
                }
                else
                {
                    items.Add(new ReturnReviewRequestItem(item.ItemId, item.Decision, item.CheckingDescription, item.StockDisposition));
                }
            }
        }
        ReviewReturnTicket_UCOutput output = await _sender.Send(new ReviewReturnTicket_UCInput(this.GetActorId(), ticketId, items), cancellationToken);
        return Ok(new ApiSuccessResponse<ReviewReturnTicket_UCOutput>(output, ResponseMessage.ReturnTicketReviewed));
    }
}
