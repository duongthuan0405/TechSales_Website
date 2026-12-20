using AuthModule.Contracts;
using AuthModule.Application.Messages;
using CommonModule.Presentation.ApiResponseModels;
using CommonModule.Presentation.Extensions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AuthModule.Presentation.Controllers;

[ApiController]
[Authorize]
[Route("api/actor-profiles")]
public sealed class ActorProfilesController : ControllerBase
{
    private readonly IActorProfiles _profiles;

    public ActorProfilesController(IActorProfiles profiles) => _profiles = profiles;

    [HttpGet]
    public async Task<IActionResult> Get([FromQuery] List<Guid>? ids, CancellationToken cancellationToken)
    {
        List<Guid> requested = (ids ?? []).Where(id => id != Guid.Empty).Distinct().Take(100).ToList();
        bool viewerIsStaff = User.IsInRole("Staff") || User.IsInRole("Business Admin") ||
            User.IsInRole("Technical Admin");
        List<ActorProfileSnapshot> profiles = await _profiles.GetVisibleAsync(requested, this.GetActorId(),
            viewerIsStaff,
            cancellationToken);
        return Ok(new ApiSuccessResponse<List<ActorProfileSnapshot>>(profiles, ResponseMessage.SuccessActorProfiles));
    }
}
