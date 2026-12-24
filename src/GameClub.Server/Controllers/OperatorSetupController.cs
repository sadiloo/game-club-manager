using GameClub.Server.Setup;
using Microsoft.AspNetCore.Mvc;

namespace GameClub.Server.Controllers;

[ApiController]
[Route("api/operator/setup")]
public sealed class OperatorSetupController(FirstRunSetupService setup) : ControllerBase
{
    public sealed record SetupRequest(List<FirstRunSetupUserRequest>? Users);

    [HttpGet("status")]
    public async Task<IActionResult> Status(CancellationToken ct)
    {
        var status = await setup.GetStatusAsync(ct);
        return Ok(new { needsSetup = status.NeedsSetup, canSetupHere = status.CanSetupHere });
    }

    [HttpPost]
    public async Task<IActionResult> Complete(SetupRequest body, CancellationToken ct)
    {
        var created = await setup.CompleteAsync(body.Users, ct);
        return Ok(new { created });
    }
}
