using AfterSaleModule.Application.Messages;
using AfterSaleModule.Application.UseCases.GetReturnTicketById;
using AfterSaleModule.Application.UseCases.GetReturnTickets;
using AfterSaleModule.Presentation.DTOs;
using CommonModule.Presentation.ApiResponseModels;
using CommonModule.Presentation.Extensions;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace AfterSaleModule.Presentation.Controllers;

[ApiController]
[Route("api/after-sale/returns/my")]
[Authorize]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class MyReturnTicketsController : ControllerBase
{
    private readonly ISender _sender;

    public MyReturnTicketsController(ISender sender)
    {
        _sender = sender;
    }

    [HttpGet]
    [ProducesResponseType(typeof(ApiSuccessResponse<GetReturnTickets_UCOutput>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Get([FromQuery] ReturnTicketsQuery query, CancellationToken cancellationToken)
    {
        Guid actorId = this.GetActorId();
        GetReturnTickets_UCOutput output = await _sender.Send(new GetReturnTickets_UCInput(actorId, false,
            actorId, query.Status, query.OrderId, query.ContactPhone, query.From, query.To, query.PageNumber, query.PageSize), cancellationToken);
        return Ok(new ApiSuccessResponse<GetReturnTickets_UCOutput>(output, ResponseMessage.ReturnTicketsRetrieved));
    }

    [HttpGet("{ticketId:guid}")]
    [ProducesResponseType(typeof(ApiSuccessResponse<GetReturnTicketById_UCOutput>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(Guid ticketId, CancellationToken cancellationToken)
    {
        GetReturnTicketById_UCOutput output = await _sender.Send(new GetReturnTicketById_UCInput(this.GetActorId(), false, ticketId), cancellationToken);
        return Ok(new ApiSuccessResponse<GetReturnTicketById_UCOutput>(output, ResponseMessage.ReturnTicketRetrieved));
    }
}
