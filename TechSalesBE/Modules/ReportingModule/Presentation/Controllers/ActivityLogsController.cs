using CommonModule.Presentation.ApiResponseModels;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using ReportingModule.Application.UseCases.ActivityLogs.GetActivityLogs;
using ReportingModule.Presentation.Authorization;

namespace ReportingModule.Presentation.Controllers;

[ApiController]
[Authorize(Roles = RoleAccess.ActivityLogReaders)]
[Route("api/admin/activity-logs")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class ActivityLogsController : ControllerBase
{
    private readonly ISender _sender;

    public ActivityLogsController(ISender sender) => _sender = sender;

    [HttpGet]
    [ProducesResponseType(typeof(ApiSuccessResponse<GetActivityLogs_UCOutput>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> GetActivityLogs(
        CancellationToken cancellationToken,
        [FromQuery] Guid? actorUserId = null,
        [FromQuery] string? source = null,
        [FromQuery] string? module = null,
        [FromQuery] string? action = null,
        [FromQuery] string? entityType = null,
        [FromQuery] Guid? entityId = null,
        [FromQuery] string? result = null,
        [FromQuery] DateTimeOffset? from = null,
        [FromQuery] DateTimeOffset? to = null,
        [FromQuery] int pageNumber = 1,
        [FromQuery] int pageSize = 20)
    {
        var input = new GetActivityLogs_UCInput(actorUserId, source, module, action, entityType,
            entityId, result, from, to, pageNumber, pageSize);
        GetActivityLogs_UCOutput output = await _sender.Send(input, cancellationToken);
        return Ok(new ApiSuccessResponse<GetActivityLogs_UCOutput>(output, "Đã lấy nhật ký hoạt động."));
    }
}
