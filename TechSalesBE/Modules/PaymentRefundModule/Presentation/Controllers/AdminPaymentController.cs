using CommonModule.Presentation.ApiResponseModels;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using PaymentRefundModule.Application.Constants;
using PaymentRefundModule.Application.UseCases.GetPaymentsForStaff;
using PaymentRefundModule.Application.UseCases.ConfirmCashPayment;
using PaymentRefundModule.Application.UseCases.CheckoutPaymentByRefForManagement;
using PaymentRefundModule.Application.UseCases.ReplacePaymentForManagement;
using PaymentRefundModule.Application.UseCases.CreatePaymentForManagement;
using PaymentRefundModule.Domain.Enums;
using PaymentRefundModule.Presentation.Authorization;
using PaymentRefundModule.Presentation.DTOs;

namespace PaymentRefundModule.Presentation.Controllers;

[ApiController]
[Authorize(Roles = RoleAccess.PaymentManagement)]
[Route("api/admin/payments")]
public sealed class AdminPaymentController : ControllerBase
{
    private readonly ISender _sender;

    public AdminPaymentController(ISender sender)
    {
        _sender = sender;
    }

    [HttpPost("{id:guid}/confirm-cash")]
    [ProducesResponseType(typeof(ApiSuccessResponse<ConfirmCashPayment_UCOutput>), StatusCodes.Status200OK)]
    public async Task<IActionResult> ConfirmCashPayment(Guid id, CancellationToken cancellationToken)
    {
        ConfirmCashPayment_UCOutput output = await _sender.Send(new ConfirmCashPayment_UCInput(id), cancellationToken);
        return Ok(new ApiSuccessResponse<ConfirmCashPayment_UCOutput>(output));
    }

    [HttpGet]
    [ProducesResponseType(typeof(ApiSuccessResponse<GetPaymentsForStaff_UCOutput>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetPayments(
        [FromQuery] int pageNumber = PaginationLimits.DefaultPageNumber,
        [FromQuery] int pageSize = PaginationLimits.DefaultPageSize,
        [FromQuery] string? type = null, [FromQuery] string? status = null,
        [FromQuery] Guid? refId = null, CancellationToken cancellationToken = default)
    {
        GetPaymentsForStaff_UCOutput output = await _sender.Send(
            new GetPaymentsForStaff_UCInput(pageNumber, pageSize, type, status, refId), cancellationToken);
        return Ok(new ApiSuccessResponse<GetPaymentsForStaff_UCOutput>(output));
    }

    [HttpPost("checkout/by-ref")]
    [ProducesResponseType(typeof(ApiSuccessResponse<CheckoutPaymentByRefForManagement_UCOutput>), StatusCodes.Status200OK)]
    public async Task<IActionResult> CheckoutByRef([FromBody] ManagementCheckoutByRefRequest input,
        CancellationToken cancellationToken)
    {
        CheckoutPaymentByRefForManagement_UCOutput output = await _sender.Send(new CheckoutPaymentByRefForManagement_UCInput(
            input.Type, input.RefId, input.TransactionMethodId, HttpContext.Connection.RemoteIpAddress?.ToString()), cancellationToken);
        return Ok(new ApiSuccessResponse<CheckoutPaymentByRefForManagement_UCOutput>(output));
    }

    [HttpPost("replace")]
    [ProducesResponseType(typeof(ApiSuccessResponse<ReplacePaymentForManagement_UCOutput>), StatusCodes.Status200OK)]
    public async Task<IActionResult> ReplacePayment([FromBody] ReplacePaymentRequestDto input,
        CancellationToken cancellationToken)
    {
        ReplacePaymentForManagement_UCOutput output = await _sender.Send(
            new ReplacePaymentForManagement_UCInput(input.Type, input.RefId, input.TransactionMethodId), cancellationToken);
        return Ok(new ApiSuccessResponse<ReplacePaymentForManagement_UCOutput>(output));
    }

    [HttpPost]
    [ProducesResponseType(typeof(ApiSuccessResponse<CreatePaymentForManagement_UCOutput>), StatusCodes.Status201Created)]
    public async Task<IActionResult> CreatePayment([FromBody] CreatePaymentRequestDto input, CancellationToken cancellationToken)
    {
        CreatePaymentForManagement_UCOutput output = await _sender.Send(new CreatePaymentForManagement_UCInput(
            input.Type, input.RefId, input.TransactionMethodId), cancellationToken);
        return StatusCode(StatusCodes.Status201Created, new ApiSuccessResponse<CreatePaymentForManagement_UCOutput>(output));
    }
}

public sealed record ManagementCheckoutByRefRequest(string? Type, Guid RefId, Guid? TransactionMethodId);
