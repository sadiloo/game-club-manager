using System.Text;
using System.Text.Json;
using GameClub.Server.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace GameClub.Server.Controllers;

[ApiController]
[Route("api/operator/settings/rounding")]
public sealed class OperatorRoundingSettingsController(RoundingSettingsService settings) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Get(CancellationToken ct)
    {
        var dto = await settings.GetAsync(ct);
        return Ok(ToJson(dto));
    }

    [HttpPut]
    public async Task<IActionResult> Put(CancellationToken ct)
    {
        // B1: role check before body parse so Operator still gets 403 on malformed JSON.
        settings.EnsureMayWrite();

        JsonElement root;
        try
        {
            Request.EnableBuffering();
            using var reader = new StreamReader(Request.Body, Encoding.UTF8, detectEncodingFromByteOrderMarks: false, leaveOpen: true);
            var raw = await reader.ReadToEndAsync(ct);
            if (string.IsNullOrWhiteSpace(raw))
            {
                throw new ApiException(
                    StatusCodes.Status400BadRequest,
                    "invalid_money",
                    RoundingSettingsService.InvalidMoneyMessage);
            }

            using var doc = JsonDocument.Parse(raw);
            root = doc.RootElement.Clone();
        }
        catch (JsonException)
        {
            throw new ApiException(
                StatusCodes.Status400BadRequest,
                "invalid_money",
                RoundingSettingsService.InvalidMoneyMessage);
        }

        var dto = await settings.UpdateAsync(root, ct);
        return Ok(ToJson(dto));
    }

    private static object ToJson(RoundingSettingsDto dto) => new
    {
        enabled = dto.Enabled,
        stepToman = dto.StepToman,
        direction = dto.Direction,
        applyToWallet = dto.ApplyToWallet,
        walletMinBillToman = dto.WalletMinBillToman,
        allowWalletShortBalanceDebt = dto.AllowWalletShortBalanceDebt,
    };
}
