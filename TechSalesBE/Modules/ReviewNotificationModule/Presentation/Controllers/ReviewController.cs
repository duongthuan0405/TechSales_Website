using CommonModule.Presentation.ApiResponseModels;
using CommonModule.Presentation.Extensions;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using ReviewNotificationModule.Application.Constants;
using ReviewNotificationModule.Application.Messages;
using ReviewNotificationModule.Application.UseCases.Reviews.CreateReview;
using ReviewNotificationModule.Application.UseCases.Reviews.CreateReviewResponse;
using ReviewNotificationModule.Application.UseCases.Reviews.DeleteReview;
using ReviewNotificationModule.Application.UseCases.Reviews.GetProductReviews;
using ReviewNotificationModule.Application.UseCases.Reviews.GetReviewsForManagement;
using ReviewNotificationModule.Application.UseCases.Reviews.HideReview;
using ReviewNotificationModule.Application.UseCases.Reviews.ShowReview;
using ReviewNotificationModule.Application.UseCases.Reviews.UpdateMyReview;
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

    [HttpPut("{reviewId:guid}")]
    [Authorize(Roles = RoleAccess.Customer)]
    [ProducesResponseType(typeof(ApiSuccessResponse<UpdateMyReview_UCOutput>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> UpdateMyReview([FromRoute] Guid reviewId, [FromBody] UpdateMyReviewRequest request,
        CancellationToken cancellationToken)
    {
        UpdateMyReview_UCInput input = new UpdateMyReview_UCInput(this.GetActorId(), reviewId, request.Rating, request.Comment);
        UpdateMyReview_UCOutput output = await _sender.Send(input, cancellationToken);
        return Ok(new ApiSuccessResponse<UpdateMyReview_UCOutput>(output, UpdateMyReviewMessages.Updated));
    }

    [HttpGet("product/{productId:guid}")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(ApiSuccessResponse<GetProductReviews_UCOutput>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> GetProductReviews([FromRoute] Guid productId, CancellationToken cancellationToken,
        [FromQuery] int pageNumber = ReviewPagination.DefaultPageNumber, [FromQuery] int pageSize = ReviewPagination.DefaultPageSize)
    {
        Guid? viewerId = null;
        if (User.Identity?.IsAuthenticated == true)
        {
            viewerId = this.GetActorId();
        }

        GetProductReviews_UCInput input = new GetProductReviews_UCInput(productId, viewerId, pageNumber, pageSize);
        GetProductReviews_UCOutput output = await _sender.Send(input, cancellationToken);
        return Ok(new ApiSuccessResponse<GetProductReviews_UCOutput>(output, GetProductReviewsMessages.Retrieved));
    }

    [HttpGet("management")]
    [HttpGet("management/product/{productId:guid}")]
    [Authorize(Roles = RoleAccess.ReviewManagers)]
    [ProducesResponseType(typeof(ApiSuccessResponse<GetReviewsForManagement_UCOutput>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> GetReviewsForManagement(CancellationToken cancellationToken,
        [FromRoute] Guid? productId = null,
        [FromQuery] string? status = null, [FromQuery] int? rating = null,
        [FromQuery] int pageNumber = ReviewPagination.DefaultPageNumber, [FromQuery] int pageSize = ReviewPagination.DefaultPageSize)
    {
        GetReviewsForManagement_UCInput input = new GetReviewsForManagement_UCInput(productId, status, rating, pageNumber, pageSize);
        GetReviewsForManagement_UCOutput output = await _sender.Send(input, cancellationToken);
        return Ok(new ApiSuccessResponse<GetReviewsForManagement_UCOutput>(output, GetReviewsForManagementMessages.Retrieved));
    }

    [HttpPut("{reviewId:guid}/hide")]
    [Authorize(Roles = RoleAccess.ReviewManagers)]
    [ProducesResponseType(typeof(ApiSuccessResponse<HideReview_UCOutput>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> HideReview([FromRoute] Guid reviewId, CancellationToken cancellationToken)
    {
        HideReview_UCInput input = new HideReview_UCInput(reviewId);
        HideReview_UCOutput output = await _sender.Send(input, cancellationToken);
        return Ok(new ApiSuccessResponse<HideReview_UCOutput>(output, HideReviewMessages.Hidden));
    }

    [HttpPut("{reviewId:guid}/show")]
    [Authorize(Roles = RoleAccess.ReviewManagers)]
    [ProducesResponseType(typeof(ApiSuccessResponse<ShowReview_UCOutput>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> ShowReview([FromRoute] Guid reviewId, CancellationToken cancellationToken)
    {
        ShowReview_UCInput input = new ShowReview_UCInput(reviewId);
        ShowReview_UCOutput output = await _sender.Send(input, cancellationToken);
        return Ok(new ApiSuccessResponse<ShowReview_UCOutput>(output, ShowReviewMessages.Shown));
    }

    [HttpDelete("{reviewId:guid}")]
    [Authorize(Roles = RoleAccess.ReviewManagers)]
    [ProducesResponseType(typeof(ApiSuccessResponse<DeleteReview_UCOutput>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> DeleteReview([FromRoute] Guid reviewId, CancellationToken cancellationToken)
    {
        DeleteReview_UCInput input = new DeleteReview_UCInput(reviewId);
        DeleteReview_UCOutput output = await _sender.Send(input, cancellationToken);
        return Ok(new ApiSuccessResponse<DeleteReview_UCOutput>(output, DeleteReviewMessages.Deleted));
    }

    [HttpPost("{reviewId:guid}/responses")]
    [Authorize(Roles = RoleAccess.ReviewManagers)]
    [ProducesResponseType(typeof(ApiSuccessResponse<CreateReviewResponse_UCOutput>), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> CreateReviewResponse([FromRoute] Guid reviewId,
        [FromBody] CreateReviewResponseRequest request, CancellationToken cancellationToken)
    {
        CreateReviewResponse_UCInput input = new CreateReviewResponse_UCInput(reviewId, this.GetActorId(), request.Content);
        CreateReviewResponse_UCOutput output = await _sender.Send(input, cancellationToken);
        ApiSuccessResponse<CreateReviewResponse_UCOutput> response =
            new ApiSuccessResponse<CreateReviewResponse_UCOutput>(output, CreateReviewResponseMessages.Created);
        return StatusCode(StatusCodes.Status201Created, response);
    }
}
