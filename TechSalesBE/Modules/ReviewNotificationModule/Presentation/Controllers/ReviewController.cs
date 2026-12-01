using CommonModule.Presentation.ApiResponseModels;
using CommonModule.Presentation.Extensions;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using ReviewNotificationModule.Application.Messages;
using ReviewNotificationModule.Application.UseCases.Reviews.CreateReview;
using ReviewNotificationModule.Presentation.Authorization;
using ReviewNotificationModule.Presentation.DTOs;

namespace ReviewNotificationModule.Presentation.Controllers;

[ApiController]
[Route("api/reviews")]
public sealed class ReviewController : ControllerBase
{
    private readonly ISender _sender;

    public ReviewController(ISender sender)
    {
        _sender = sender;
    }

    [HttpPost]
    [Authorize(Roles = RoleAccess.Customer)]
    [ProducesResponseType(typeof(ApiSuccessResponse<CreateReview_UCOutput>), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> CreateReview([FromBody] CreateReviewRequest request, CancellationToken cancellationToken)
    {
        CreateReview_UCInput input = new CreateReview_UCInput(this.GetActorId(), request.ProductId, request.Rating, request.Comment);
        CreateReview_UCOutput output = await _sender.Send(input, cancellationToken);
        ApiSuccessResponse<CreateReview_UCOutput> response =
            new ApiSuccessResponse<CreateReview_UCOutput>(output, CreateReviewMessages.Created);
        return StatusCode(StatusCodes.Status201Created, response);
    }
}
