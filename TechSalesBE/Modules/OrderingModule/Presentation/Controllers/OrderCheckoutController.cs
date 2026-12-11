using CommonModule.Presentation.ApiResponseModels;
using CommonModule.Presentation.Extensions;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using OrderingModule.Application.Messages;
using OrderingModule.Application.UseCases.Orders.CreateOrder;
using OrderingModule.Application.UseCases.Orders.PreviewCheckout;
using OrderingModule.Domain.ValueObjects;
using OrderingModule.Presentation.DTOs;

namespace OrderingModule.Presentation.Controllers;

[ApiController]
[Authorize]
[Route("api/orders")]
public sealed class OrderCheckoutController : ControllerBase
{
    private readonly ISender _sender;

    public OrderCheckoutController(ISender sender)
    {
        _sender = sender;
    }

    [HttpPost("checkout/preview")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [ProducesResponseType(typeof(ApiSuccessResponse<PreviewCheckout_UCOutput>), StatusCodes.Status200OK)]
    public async Task<IActionResult> PreviewCheckout([FromBody] CheckoutRequest request, CancellationToken cancellationToken)
    {
        List<CheckoutRequestedItem>? items = MapItems(request.Items);
        PreviewCheckout_UCInput input = new PreviewCheckout_UCInput(this.GetActorId(), items,
            request.AddressId, request.VoucherCode);
        PreviewCheckout_UCOutput output = await _sender.Send(input, cancellationToken);
        ApiSuccessResponse<PreviewCheckout_UCOutput> response = new ApiSuccessResponse<PreviewCheckout_UCOutput>(
            output, ResponseMessage.CheckoutPreviewed);
        return Ok(response);
    }

    [HttpPost]
    [ProducesResponseType(typeof(ApiSuccessResponse<CreateOrder_UCOutput>), StatusCodes.Status201Created)]
    public async Task<IActionResult> CreateOrder([FromBody] CheckoutRequest request, CancellationToken cancellationToken)
    {
        List<CheckoutRequestedItem>? items = MapItems(request.Items);
        CreateOrder_UCInput input = new CreateOrder_UCInput(this.GetActorId(), items,
            request.AddressId, request.VoucherCode, request.TransactionMethodId);
        CreateOrder_UCOutput output = await _sender.Send(input, cancellationToken);
        string message = ResponseMessage.CheckoutCreated;
        if (!output.CartUpdated)
        {
            message = ResponseMessage.CheckoutCreatedCartNotUpdated;
        }
        if (!output.PaymentInitialized)
        {
            message = ResponseMessage.CheckoutCreatedPaymentNotInitialized;
        }

        ApiSuccessResponse<CreateOrder_UCOutput> response = new ApiSuccessResponse<CreateOrder_UCOutput>(output, message);
        return StatusCode(StatusCodes.Status201Created, response);
    }

    private static List<CheckoutRequestedItem>? MapItems(List<CheckoutItemRequest?>? items)
    {
        if (items == null)
        {
            return null;
        }

        List<CheckoutRequestedItem> result = new List<CheckoutRequestedItem>();
        foreach (CheckoutItemRequest? item in items)
        {
            if (item == null)
            {
                result.Add(new CheckoutRequestedItem(Guid.Empty, 0));
            }
            else
            {
                result.Add(new CheckoutRequestedItem(item.ProductId, item.Quantity));
            }
        }

        return result;
    }
}
