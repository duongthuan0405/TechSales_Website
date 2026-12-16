using AfterSaleModule.Application.Messages;
using AfterSaleModule.Application.UseCases.GetRepairBilling;
using AfterSaleModule.Presentation.Authorization;
using CommonModule.Presentation.ApiResponseModels;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace AfterSaleModule.Presentation.Controllers;

[ApiController]
[Route("api/after-sale/repairs/management")]
[Authorize(Roles = RoleAccess.StaffAndAdministrators)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class RepairTicketBillingController : ControllerBase
{
    private readonly ISender _sender;

    public RepairTicketBillingController(ISender sender)
    {
        _sender = sender;
    }

    [HttpGet("{ticketId:guid}/billing")]
    [ProducesResponseType(typeof(ApiSuccessResponse<GetRepairBilling_UCOutput>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetBilling(Guid ticketId, CancellationToken cancellationToken)
    {
        GetRepairBilling_UCInput input = new GetRepairBilling_UCInput(ticketId);
        GetRepairBilling_UCOutput output = await _sender.Send(input, cancellationToken);
        return Ok(new ApiSuccessResponse<GetRepairBilling_UCOutput>(output,
            ResponseMessage.RepairBillingRetrieved));
    }
}
