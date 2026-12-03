using CommonModule.Presentation.ApiResponseModels;
using CommonModule.Presentation.Extensions;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using OrderingModule.Application.Messages;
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
