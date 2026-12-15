using AfterSaleModule.Application.Messages;
using AfterSaleModule.Application.UseCases.CreateReturnTicket;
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
[Route("api/after-sale/returns")]
[Authorize(Roles = RoleAccess.StaffAndAdministrators)]
public sealed class ReturnTicketIntakeController : ControllerBase
{
    private readonly ISender _sender;

    public ReturnTicketIntakeController(ISender sender)
    {
        _sender = sender;
    }

    [HttpPost]
    [ProducesResponseType(typeof(ApiSuccessResponse<CreateReturnTicket_UCOutput>), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Create([FromBody] CreateReturnTicketRequest request, CancellationToken cancellationToken)
    {
        List<AfterSaleSerialKey> items = new List<AfterSaleSerialKey>();
        if (request.Items != null)
        {
            foreach (CreateReturnTicketItemRequest? item in request.Items)
            {
                if (item == null)
                {
                    items.Add(null!);
                }
                else
                {
                    items.Add(new AfterSaleSerialKey(item.ProductId, item.SerialNumber));
                }
            }
        }
        CreateReturnTicket_UCInput input = new CreateReturnTicket_UCInput(this.GetActorId(), request.ReasonDescription,
            request.ContactName, request.ContactPhone, request.ContactNote, items);
        CreateReturnTicket_UCOutput output = await _sender.Send(input, cancellationToken);
        return CreatedAtAction(nameof(ReturnTicketManagementQueryController.GetById), "ReturnTicketManagementQuery",
            new { ticketId = output.Id }, new ApiSuccessResponse<CreateReturnTicket_UCOutput>(output, ResponseMessage.ReturnTicketCreated));
    }
}
