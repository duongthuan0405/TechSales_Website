using AfterSaleModule.Application.Messages;
using AfterSaleModule.Application.UseCases.StartRepairItem;
using AfterSaleModule.Presentation.Authorization;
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
public sealed class RepairItemProgressController : ControllerBase
{
    private readonly ISender _sender;

    public RepairItemProgressController(ISender sender)
    {
        _sender = sender;
    }

    [HttpPut("{ticketId:guid}/items/{itemId:guid}/start")]
    [ProducesResponseType(typeof(ApiSuccessResponse<StartRepairItem_UCOutput>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Start(Guid ticketId, Guid itemId, CancellationToken cancellationToken)
    {
        StartRepairItem_UCInput input = new StartRepairItem_UCInput(
            this.GetActorId(), ticketId, itemId);
        StartRepairItem_UCOutput output = await _sender.Send(input, cancellationToken);
        return Ok(new ApiSuccessResponse<StartRepairItem_UCOutput>(output,
            ResponseMessage.RepairItemStarted));
    }
}
