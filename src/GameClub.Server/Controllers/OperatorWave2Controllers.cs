using GameClub.Billing;
using GameClub.Server.Operator;
using GameClub.Server.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace GameClub.Server.Controllers;

[ApiController]
[Route("api/operator/stations/admin")]
public sealed class OperatorStationAdminController(OperatorStationAdminService stations) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List(CancellationToken ct) => Ok(await stations.ListAdminAsync(ct));

    [HttpGet("{id}")]
    public async Task<IActionResult> GetOne(string id, CancellationToken ct) => Ok(await stations.GetAdminAsync(id, ct));

    public sealed record StationAdminCreateBody(string Id, string Name, string GroupId);

    [HttpPost]
    public async Task<IActionResult> Create(StationAdminCreateBody body, CancellationToken ct)
    {
        var station = await stations.CreateAsync(body.Id, body.Name, body.GroupId, ct);
        return Created($"/api/operator/stations/admin/{station.Id}", await stations.GetAdminAsync(station.Id, ct));
    }

    public sealed record StationAdminPatchBody(string? Name, string? GroupId);

    [HttpPatch("{id}")]
    public async Task<IActionResult> Patch(string id, StationAdminPatchBody body, CancellationToken ct)
    {
        await stations.UpdateAsync(id, body.Name, body.GroupId, ct);
        return Ok(await stations.GetAdminAsync(id, ct));
    }

    [HttpPost("{id}/deactivate")]
    public async Task<IActionResult> Deactivate(string id, CancellationToken ct)
    {
        await stations.DeactivateAsync(id, ct);
        return Ok(await stations.GetAdminAsync(id, ct));
    }

    [HttpPost("{id}/activate")]
    public async Task<IActionResult> Activate(string id, CancellationToken ct)
    {
        await stations.ActivateAsync(id, ct);
        return Ok(await stations.GetAdminAsync(id, ct));
    }
}

[ApiController]
[Route("api/operator/console-table-rates")]
public sealed class OperatorConsoleTableRatesController(ConsoleTableRateAdminService rates) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List(CancellationToken ct) => Ok(await rates.ListAsync(ct));

    [HttpGet("{groupId}")]
    public async Task<IActionResult> GetOne(string groupId, CancellationToken ct) => Ok(await rates.GetGroupAsync(groupId, ct));

    public sealed record PutConsoleTableRatesBody(IReadOnlyList<ConsoleTableRateCellDto> Cells);

    public sealed record ConsoleTableRateCellDto(int PlayerCount, string Mode, bool IsSpecialBand, long HourlyToman);

    [HttpPut("{groupId}")]
    public async Task<IActionResult> Put(string groupId, PutConsoleTableRatesBody? body, CancellationToken ct)
    {
        rates.RequireManager();
        if (body?.Cells is null)
        {
            throw new ApiException(StatusCodes.Status400BadRequest, "invalid_rate", ConsoleTableRateAdminService.InvalidRateMessage);
        }

        var cells = body.Cells.Select(c =>
        {
            if (!Enum.TryParse<PlayMode>(c.Mode, true, out var mode))
            {
                throw new ApiException(StatusCodes.Status400BadRequest, "invalid_mode", "Invalid mode.");
            }

            return new ConsoleTableRateCellInput(c.PlayerCount, mode, c.IsSpecialBand, c.HourlyToman);
        }).ToList();
        return Ok(await rates.PutAsync(groupId, cells, ct));
    }
}

[ApiController]
[Route("api/operator")]
public sealed class OperatorWave2PanelController(
    SessionTransferPreviewService transferPreview,
    StationStartQuoteService startQuote,
    OperatorUserAdminService userAdmin,
    OperatorCatalogService catalog) : ControllerBase
{
    [HttpGet("sessions/{sessionId:guid}/transfer-preview")]
    public async Task<IActionResult> TransferPreview(
        Guid sessionId,
        [FromQuery] string? targetStationId,
        CancellationToken ct)
    {
        var result = await transferPreview.TransferPreviewAsync(sessionId, targetStationId, ct);
        return Ok(new
        {
            sourceLeg = result.SourceLeg,
            targetLeg = result.TargetLeg,
            explanationText = result.ExplanationText,
        });
    }

    [HttpGet("stations/{stationId}/start-quote")]
    public async Task<IActionResult> StartQuote(
        string stationId,
        [FromQuery] int? playerCount,
        [FromQuery] string? mode,
        [FromQuery] bool? isOnline,
        CancellationToken ct)
        => Ok(await startQuote.GetStartQuoteAsync(stationId, playerCount, mode, isOnline, ct));

    [HttpPost("catalog/items/{id}/deactivate")]
    public async Task<IActionResult> DeactivateCatalogItem(string id, CancellationToken ct)
    {
        await catalog.DeactivateItemAsync(id, ct);
        return NoContent();
    }

    [HttpPost("users/{id:guid}/deactivate")]
    public async Task<IActionResult> DeactivateUser(Guid id, CancellationToken ct)
    {
        await userAdmin.DeactivateAsync(id, ct);
        return NoContent();
    }

    [HttpPost("users/{id:guid}/activate")]
    public async Task<IActionResult> ActivateUser(Guid id, CancellationToken ct)
    {
        await userAdmin.ActivateAsync(id, ct);
        return NoContent();
    }

    public sealed record PatchUserRoleBody(string Role);

    [HttpPatch("users/{id:guid}/role")]
    public async Task<IActionResult> PatchUserRole(Guid id, PatchUserRoleBody body, CancellationToken ct)
    {
        await userAdmin.UpdateRoleAsync(id, body.Role, ct);
        var user = await userAdmin.GetUserAsync(id, ct);
        return Ok(user);
    }

    public sealed record PatchUserPinBody(string Pin);

    [HttpPatch("users/{id:guid}/pin")]
    public async Task<IActionResult> PatchUserPin(Guid id, PatchUserPinBody body, CancellationToken ct)
    {
        await userAdmin.ChangePinAsync(id, body.Pin, ct);
        return NoContent();
    }

}
