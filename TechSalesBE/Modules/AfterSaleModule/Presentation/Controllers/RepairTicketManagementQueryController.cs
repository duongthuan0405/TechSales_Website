using AfterSaleModule.Application.Messages;
using AfterSaleModule.Application.UseCases.GetRepairTicketById;
using AfterSaleModule.Application.UseCases.GetRepairTickets;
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
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class RepairTicketManagementQueryController : ControllerBase
{
    private readonly ISender _sender;

    public RepairTicketManagementQueryController(ISender sender)
    {
        _sender = sender;
    }

    [HttpGet]
    [ProducesResponseType(typeof(ApiSuccessResponse<GetRepairTickets_UCOutput>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Get([FromQuery] RepairTicketsQuery query, CancellationToken cancellationToken)
    {
        GetRepairTickets_UCInput input = new GetRepairTickets_UCInput(this.GetActorId(), true,
            query.PageNumber, query.PageSize, query.Status, query.ItemStatus, query.CustomerId,
            query.ContactPhone, query.SerialNumber, query.From, query.To);
        GetRepairTickets_UCOutput output = await _sender.Send(input, cancellationToken);
        return Ok(new ApiSuccessResponse<GetRepairTickets_UCOutput>(output, ResponseMessage.RepairTicketsRetrieved));
    }

    [HttpGet("{ticketId:guid}")]
    [ProducesResponseType(typeof(ApiSuccessResponse<GetRepairTicketById_UCOutput>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(Guid ticketId, CancellationToken cancellationToken)
    {
        GetRepairTicketById_UCInput input = new GetRepairTicketById_UCInput(
            this.GetActorId(), true, ticketId);
        GetRepairTicketById_UCOutput output = await _sender.Send(input, cancellationToken);
        return Ok(new ApiSuccessResponse<GetRepairTicketById_UCOutput>(output, ResponseMessage.RepairTicketRetrieved));
    }
}
