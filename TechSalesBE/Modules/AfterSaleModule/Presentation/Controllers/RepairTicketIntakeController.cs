using AfterSaleModule.Application.Messages;
using AfterSaleModule.Application.UseCases.CreateRepairTicket;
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
[Route("api/after-sale/repairs")]
[Authorize(Roles = RoleAccess.StaffAndAdministrators)]
public sealed class RepairTicketIntakeController : ControllerBase
{
    private readonly ISender _sender;

    public RepairTicketIntakeController(ISender sender)
    {
        _sender = sender;
    }

    [HttpPost]
    [ProducesResponseType(typeof(ApiSuccessResponse<CreateRepairTicket_UCOutput>), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Create([FromBody] CreateRepairTicketRequest request, CancellationToken cancellationToken)
    {
        List<CreateRepairTicketItemInput?>? items = request.Items?.Select(item => item == null
            ? null
            : new CreateRepairTicketItemInput(item.ProductId, item.SerialNumber,
                item.ProblemDescription, item.ReceivedCondition)).ToList();
        CreateRepairTicket_UCInput input = new CreateRepairTicket_UCInput(this.GetActorId(), request.ContactName,
            request.ContactPhone, request.ContactNote, request.Note, items);
        CreateRepairTicket_UCOutput output = await _sender.Send(input, cancellationToken);
        return StatusCode(StatusCodes.Status201Created,
            new ApiSuccessResponse<CreateRepairTicket_UCOutput>(output, ResponseMessage.RepairTicketCreated));
    }
}
