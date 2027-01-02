using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using GameClub.Billing;
using GameClub.Server.Data;
using GameClub.Server.Data.Entities;
using GameClub.Server.Operator;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;

namespace GameClub.Server.Services;

public sealed class RoundingSettingsService(
    AppDbContext db,
    AuditService audit,
    OperatorContext context)
{
    public const string InvalidMoneyMessage = OperatorStrictMoneyJson.InvalidMoneyMessage;
    public const string InvalidRoundingMessage = "گام گرد کردن باید بیشتر از صفر باشد.";
    public const string AuditAction = "rounding.settings";

    public async Task<RoundingSettingsDto> GetAsync(CancellationToken ct = default)
    {
        var stored = await db.BranchRounding.AsNoTracking().FirstOrDefaultAsync(ct);
        if (stored is not null)
        {
            return MapAsStored(stored);
        }

        var row = await EnsureRowAsync(ct);
        return MapAsStored(row);
    }

    /// <summary>O14.1 live payment-time read of the singleton row (not session snapshot).</summary>
    public Task<RoundingSettingsDto> GetLiveAsync(CancellationToken ct = default)
        => GetAsync(ct);


    public static PaymentRoundingPolicy ToPaymentRoundingPolicy(RoundingSettingsDto dto)
        => new(
            dto.Enabled,
            dto.StepToman,
            ParseDirection(dto.Direction),
            // AC-4 / MI-4 / M-05: never enable wallet rounding even if DTO/DB says ApplyToWallet=true.
            ApplyToWallet: false,
            dto.WalletMinBillToman,
            dto.AllowWalletShortBalanceDebt);

    public static string ComputePreviewToken(
        RoundingSettingsDto live,
        string billKind,
        Guid billId,
        DateTime frozenAtUtc,
        long unroundedPayableToman,
        bool? pcOvershootWriteOffEnabled = null,
        long? pcOvershootWriteOffCapToman = null,
        Guid? customerId = null)
    {
        var utcFrozen = frozenAtUtc.Kind switch
        {
            DateTimeKind.Utc => frozenAtUtc,
            DateTimeKind.Local => frozenAtUtc.ToUniversalTime(),
            _ => DateTime.SpecifyKind(frozenAtUtc, DateTimeKind.Utc),
        };
        var canonical = string.Concat(
            "v1\n",
            "enabled=", live.Enabled ? "true" : "false", "\n",
            "stepToman=", live.StepToman.ToString(CultureInfo.InvariantCulture), "\n",
            "direction=", live.Direction, "\n",
            "applyToWallet=", live.ApplyToWallet ? "true" : "false", "\n",
            "walletMinBillToman=", live.WalletMinBillToman.ToString(CultureInfo.InvariantCulture), "\n",
            "allowWalletShortBalanceDebt=", live.AllowWalletShortBalanceDebt ? "true" : "false", "\n",
            "pcOvershootWriteOffEnabled=",
            (pcOvershootWriteOffEnabled ?? false) ? "true" : "false",
            "\n",
            "pcOvershootWriteOffCapToman=",
            (pcOvershootWriteOffCapToman ?? 0).ToString(CultureInfo.InvariantCulture),
            "\n",
            customerId is Guid id ? $"customer={id:D}\n" : string.Empty,
            "billKind=", billKind, "\n",
            "billId=", billId.ToString("D").ToLowerInvariant(), "\n",
            "frozenAtUtc=", utcFrozen.ToString("O", CultureInfo.InvariantCulture), "\n",
            "unroundedPayableToman=", unroundedPayableToman.ToString(CultureInfo.InvariantCulture), "\n");
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(canonical));
        return Convert.ToHexStringLower(hash);
    }

    public async Task<RoundingSettingsDto> UpdateAsync(JsonElement body, CancellationToken ct = default)
    {
        RequireManager();
        var parsed = ParseFullReplace(body);

        var row = await EnsureRowAsync(ct);
        var before = MapAsStored(row);

        // R1-B4 / AC-4: normalize before IsNoOp so legacy applyToWallet:true PUTs are no-ops
        // against the stored ApplyToWallet=false row (no duplicate audit).
        parsed = parsed with { ApplyToWallet = false };

        if (IsNoOp(row, parsed))
        {
            return before;
        }

        row.Enabled = parsed.Enabled;
        row.StepToman = parsed.StepToman;
        row.Direction = parsed.Direction;
        row.ApplyToWallet = false;
        row.WalletMinBillToman = parsed.WalletMinBillToman;
        row.AllowWalletShortBalanceDebt = parsed.AllowWalletShortBalanceDebt;

        var after = MapAsStored(row);
        audit.Stage(AuditAction, new { before, after });
        await db.SaveChangesAsync(ct);
        return after;
    }

    /// <summary>
    /// Manager-first entry for PUT: role check before any body parse (B1).
    /// </summary>
    public void EnsureMayWrite() => RequireManager();

    public static RoundingSettingsDto ParseFullReplace(JsonElement body)
    {
        if (body.ValueKind != JsonValueKind.Object)
        {
            throw InvalidMoney();
        }

        var enabled = RequireBool(body, "enabled");
        var step = RequireMoney(body, "stepToman");
        var direction = RequireDirection(body, "direction");
        var applyToWallet = RequireBool(body, "applyToWallet");
        var walletMin = RequireMoney(body, "walletMinBillToman");
        var allowDebt = RequireBool(body, "allowWalletShortBalanceDebt");

        if (step <= 0)
        {
            throw InvalidRounding();
        }

        if (walletMin < 0)
        {
            throw InvalidMoney();
        }

        return new RoundingSettingsDto(enabled, step, direction, applyToWallet, walletMin, allowDebt);
    }

    internal async Task<BranchRoundingEntity> EnsureRowAsync(CancellationToken ct)
    {
        var row = await db.BranchRounding.FirstOrDefaultAsync(ct);
        if (row is not null)
        {
            return row;
        }

        row = new BranchRoundingEntity
        {
            Id = 1,
            Enabled = true,
            StepToman = 5_000,
            Direction = "Up",
            ApplyToWallet = true,
            WalletMinBillToman = 5_000,
            AllowWalletShortBalanceDebt = true,
        };
        db.BranchRounding.Add(row);
        await db.SaveChangesAsync(ct);
        return row;
    }

    private static bool IsNoOp(BranchRoundingEntity row, RoundingSettingsDto parsed)
        => row.Enabled == parsed.Enabled
           && row.StepToman == parsed.StepToman
           && string.Equals(row.Direction, parsed.Direction, StringComparison.Ordinal)
           && row.ApplyToWallet == parsed.ApplyToWallet
           && row.WalletMinBillToman == parsed.WalletMinBillToman
           && row.AllowWalletShortBalanceDebt == parsed.AllowWalletShortBalanceDebt;

    private static RoundingSettingsDto MapAsStored(BranchRoundingEntity row)
        => new(
            row.Enabled,
            row.StepToman,
            row.Direction,
            row.ApplyToWallet,
            row.WalletMinBillToman,
            row.AllowWalletShortBalanceDebt);

    private static bool RequireBool(JsonElement body, string name)
    {
        if (!body.TryGetProperty(name, out var el))
        {
            throw InvalidMoney();
        }

        return OperatorStrictMoneyJson.ParseStrictBool(el);
    }

    private static long RequireMoney(JsonElement body, string name)
    {
        if (!body.TryGetProperty(name, out var el))
        {
            throw InvalidMoney();
        }

        return OperatorStrictMoneyJson.ParseMoney(el);
    }

    private static string RequireDirection(JsonElement body, string name)
    {
        if (!body.TryGetProperty(name, out var el))
        {
            throw InvalidMoney();
        }

        if (el.ValueKind != JsonValueKind.String)
        {
            throw InvalidRounding();
        }

        var raw = el.GetString();
        if (raw is not null && raw.Equals("Up", StringComparison.OrdinalIgnoreCase))
        {
            return "Up";
        }

        if (raw is not null && raw.Equals("Down", StringComparison.OrdinalIgnoreCase))
        {
            return "Down";
        }

        throw InvalidRounding();
    }

    private void RequireManager()
    {
        if (context.Role is not UserRole.Manager and not UserRole.Owner)
        {
            throw new ApiException(StatusCodes.Status403Forbidden, "forbidden", "Manager role required.");
        }
    }

    private static RoundingDirection ParseDirection(string? direction)
    {
        if (direction is not null && direction.Equals("Up", StringComparison.OrdinalIgnoreCase))
        {
            return RoundingDirection.Up;
        }

        if (direction is not null && direction.Equals("Down", StringComparison.OrdinalIgnoreCase))
        {
            return RoundingDirection.Down;
        }

        throw InvalidRounding();
    }

    private static ApiException InvalidMoney()
        => new(StatusCodes.Status400BadRequest, "invalid_money", InvalidMoneyMessage);

    private static ApiException InvalidRounding()
        => new(StatusCodes.Status400BadRequest, "invalid_rounding", InvalidRoundingMessage);
}

public sealed record RoundingSettingsDto(
    bool Enabled,
    long StepToman,
    string Direction,
    bool ApplyToWallet,
    long WalletMinBillToman,
    bool AllowWalletShortBalanceDebt);
