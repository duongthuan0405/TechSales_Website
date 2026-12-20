using CommonModule.Presentation.ApiResponseModels;
using CommonModule.Presentation.Extensions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using ReviewNotificationModule.Infrastructure.Services;

namespace ReviewNotificationModule.Presentation.Controllers;

[ApiController]
[Authorize]
[Route("api/notifications")]
public sealed class NotificationController : ControllerBase
{
    private readonly INotificationCenter _notifications;

    public NotificationController(INotificationCenter notifications)
    {
        _notifications = notifications;
    }

    [HttpGet]
    public async Task<IActionResult> GetMine([FromQuery] int pageNumber = 1, [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        if (pageNumber < 1 || pageSize < 1 || pageSize > 100 || (long)(pageNumber - 1) * pageSize > int.MaxValue)
        {
            return BadRequest(new ApiErrorResponse("Số trang hoặc số mục mỗi trang không hợp lệ."));
        }

        NotificationPage page = await _notifications.GetPageAsync(this.GetActorId(), pageNumber, pageSize,
            cancellationToken);
        return Ok(new ApiSuccessResponse<NotificationPage>(page));
    }

    [HttpPut("{id:guid}/read")]
    public async Task<IActionResult> MarkRead(Guid id, CancellationToken cancellationToken)
    {
        bool found = await _notifications.MarkReadAsync(this.GetActorId(), id, cancellationToken);
        if (!found)
        {
            return NotFound(new ApiErrorResponse("Không tìm thấy thông báo."));
        }

        return Ok(new ApiSuccessResponse<bool>(true));
    }

    [HttpPut("read-all")]
    public async Task<IActionResult> MarkAllRead(CancellationToken cancellationToken)
    {
        int count = await _notifications.MarkAllReadAsync(this.GetActorId(), cancellationToken);
        return Ok(new ApiSuccessResponse<int>(count));
    }

    [HttpGet("stream")]
    public async Task Stream(CancellationToken cancellationToken)
    {
        Guid userId = this.GetActorId();
        Response.ContentType = "text/event-stream";
        Response.Headers.CacheControl = "no-cache, no-transform";
        Response.Headers["X-Accel-Buffering"] = "no";
        Guid latestId = await _notifications.LatestIdAsync(userId, cancellationToken);
        await Response.WriteAsync("data: refresh\n\n", cancellationToken);
        await Response.Body.FlushAsync(cancellationToken);

        using PeriodicTimer timer = new PeriodicTimer(TimeSpan.FromSeconds(2));
        int checks = 0;
        while (await timer.WaitForNextTickAsync(cancellationToken))
        {
            Guid currentId = await _notifications.LatestIdAsync(userId, cancellationToken);
            if (currentId != latestId)
            {
                latestId = currentId;
                await Response.WriteAsync("data: refresh\n\n", cancellationToken);
                await Response.Body.FlushAsync(cancellationToken);
            }
            else if (++checks % 8 == 0)
            {
                await Response.WriteAsync(": heartbeat\n\n", cancellationToken);
                await Response.Body.FlushAsync(cancellationToken);
            }
        }
    }
}
