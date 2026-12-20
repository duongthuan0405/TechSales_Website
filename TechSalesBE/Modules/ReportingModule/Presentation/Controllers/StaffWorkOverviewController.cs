using CommonModule.Domain.Exceptions;
using CommonModule.Presentation.ApiResponseModels;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using ReportingModule.Application.Exceptions;
using ReportingModule.Application.Messages;
using ReportingModule.Application.UseCases.StaffWork.GetStaffWorkOverview;
using ReportingModule.Domain.Exceptions;
using ReportingModule.Presentation.Authorization;

namespace ReportingModule.Presentation.Controllers;

[ApiController]
[Authorize(Roles = RoleAccess.WorkOverviewReaders)]
[Route("api/reports/staff-work-overview")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class StaffWorkOverviewController : ControllerBase
{
    private readonly ISender _sender;

    public StaffWorkOverviewController(ISender sender)
    {
        _sender = sender;
    }

    [HttpGet]
    [ProducesResponseType(typeof(ApiSuccessResponse<GetStaffWorkOverview_UCOutput>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status500InternalServerError)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> Get(CancellationToken cancellationToken)
    {
        try
        {
            GetStaffWorkOverview_UCOutput output = await _sender.Send(new GetStaffWorkOverview_UCInput(), cancellationToken);
            return Ok(new ApiSuccessResponse<GetStaffWorkOverview_UCOutput>(output, ResponseMessage.StaffWorkOverviewRetrieved));
        }
        catch (StaffWorkSourceUnavailableException exception)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable,
                new ApiErrorResponse(exception.Message) { Code = StaffWorkSourceUnavailableException.Code });
        }
        catch (DomainException exception) when (exception.Code == DomainExceptionCode.InvalidStaffWorkSourceData)
        {
            return StatusCode(StatusCodes.Status500InternalServerError,
                new ApiErrorResponse(exception.Message) { Code = exception.Code });
        }
    }
}
