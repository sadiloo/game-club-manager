using System.Text.Json;
using GameClub.Server.Data.Entities;
using GameClub.Server.Operator;
using GameClub.Server.Services;
using Microsoft.AspNetCore.Http;

namespace GameClub.Server.Tests;

/// <summary>Pure domain parse/defaults for S51-09 (no HTTP host).</summary>
public sealed class S51_09_RoundingSettingsDomainTests
{
    private const string MoneyMsg = "مبلغ را درست وارد کنید.";
    private const string RoundingMsg = "گام گرد کردن باید بیشتر از صفر باشد.";

    private static JsonElement El(string json) => JsonDocument.Parse(json).RootElement.Clone();

    private static JsonElement Body(string overridesJsonObjectInner)
    {
        var json = """
            {"enabled":true,"stepToman":5000,"direction":"Up","applyToWallet":true,"walletMinBillToman":5000,"allowWalletShortBalanceDebt":true}
            """;
        using var doc = JsonDocument.Parse(json);
        var dict = new Dictionary<string, JsonElement>();
        foreach (var p in doc.RootElement.EnumerateObject())
        {
            dict[p.Name] = p.Value.Clone();
        }

        using var over = JsonDocument.Parse("{" + overridesJsonObjectInner + "}");
        foreach (var p in over.RootElement.EnumerateObject())
        {
            dict[p.Name] = p.Value.Clone();
        }

        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            writer.WriteStartObject();
            foreach (var (k, v) in dict)
            {
                writer.WritePropertyName(k);
                v.WriteTo(writer);
            }

            writer.WriteEndObject();
        }

        return JsonDocument.Parse(stream.ToArray()).RootElement.Clone();
    }

    private static void AssertCode(Action act, int status, string code, string message, string marker)
    {
        var ex = Assert.Throws<ApiException>(act);
        Assert.True(ex.Status == status, marker + " status");
        Assert.True(ex.Code == code, marker + " code was " + ex.Code);
        Assert.True(ex.Message == message, marker + " message was " + ex.Message);
    }

    [Fact]
    public void entity_defaults_match_c1_q1()
    {
        var row = new BranchRoundingEntity();
        Assert.Equal(1, row.Id);
        Assert.True(row.Enabled);
        Assert.Equal(5_000, row.StepToman);
        Assert.Equal("Up", row.Direction);
        Assert.True(row.ApplyToWallet);
        Assert.Equal(5_000, row.WalletMinBillToman);
        Assert.True(row.AllowWalletShortBalanceDebt);
    }

    [Theory]
    [InlineData("enabled")]
    [InlineData("stepToman")]
    [InlineData("direction")]
    [InlineData("applyToWallet")]
    [InlineData("walletMinBillToman")]
    [InlineData("allowWalletShortBalanceDebt")]
    public void parse_missing_required_field_invalid_money(string omit)
    {
        var parts = new Dictionary<string, string>
        {
            ["enabled"] = "true",
            ["stepToman"] = "5000",
            ["direction"] = "\"Up\"",
            ["applyToWallet"] = "true",
            ["walletMinBillToman"] = "5000",
            ["allowWalletShortBalanceDebt"] = "true",
        };
        parts.Remove(omit);
        var json = "{" + string.Join(",", parts.Select(kv => $"\"{kv.Key}\":{kv.Value}")) + "}";
        AssertCode(
            () => RoundingSettingsService.ParseFullReplace(El(json)),
            StatusCodes.Status400BadRequest,
            "invalid_money",
            MoneyMsg,
            "omit_" + omit);
    }

    [Theory]
    [InlineData("\"5000\"")]
    [InlineData("5000.5")]
    [InlineData("5e3")]
    [InlineData("null")]
    [InlineData("true")]
    [InlineData("1000000000000000")]
    public void parse_step_strict_money_rejects(string token)
        => AssertCode(
            () => RoundingSettingsService.ParseFullReplace(Body($"\"stepToman\":{token}")),
            StatusCodes.Status400BadRequest,
            "invalid_money",
            MoneyMsg,
            "step_" + token);

    [Theory]
    [InlineData("\"5000\"")]
    [InlineData("5000.5")]
    [InlineData("5e3")]
    [InlineData("null")]
    [InlineData("1000000000000000")]
    public void parse_wallet_min_strict_money_rejects(string token)
        => AssertCode(
            () => RoundingSettingsService.ParseFullReplace(Body($"\"walletMinBillToman\":{token}")),
            StatusCodes.Status400BadRequest,
            "invalid_money",
            MoneyMsg,
            "wallet_" + token);

    [Theory]
    [InlineData("\"true\"")]
    [InlineData("1")]
    [InlineData("0")]
    [InlineData("null")]
    public void parse_bool_rejects_non_json_bool(string token)
    {
        AssertCode(
            () => RoundingSettingsService.ParseFullReplace(Body($"\"enabled\":{token}")),
            StatusCodes.Status400BadRequest,
            "invalid_money",
            MoneyMsg,
            "enabled_" + token);
        AssertCode(
            () => RoundingSettingsService.ParseFullReplace(Body($"\"applyToWallet\":{token}")),
            StatusCodes.Status400BadRequest,
            "invalid_money",
            MoneyMsg,
            "apply_" + token);
        AssertCode(
            () => RoundingSettingsService.ParseFullReplace(Body($"\"allowWalletShortBalanceDebt\":{token}")),
            StatusCodes.Status400BadRequest,
            "invalid_money",
            MoneyMsg,
            "debt_" + token);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-1")]
    public void parse_step_non_positive_invalid_rounding(string token)
        => AssertCode(
            () => RoundingSettingsService.ParseFullReplace(Body($"\"stepToman\":{token}")),
            StatusCodes.Status400BadRequest,
            "invalid_rounding",
            RoundingMsg,
            "step_range_" + token);

    [Fact]
    public void parse_wallet_min_negative_invalid_money()
        => AssertCode(
            () => RoundingSettingsService.ParseFullReplace(Body("\"walletMinBillToman\":-1")),
            StatusCodes.Status400BadRequest,
            "invalid_money",
            MoneyMsg,
            "wallet_neg");

    [Fact]
    public void parse_wallet_min_zero_ok()
    {
        var dto = RoundingSettingsService.ParseFullReplace(Body("\"walletMinBillToman\":0"));
        Assert.Equal(0, dto.WalletMinBillToman);
    }

    [Fact]
    public void parse_step_one_and_max_ok()
    {
        Assert.Equal(1, RoundingSettingsService.ParseFullReplace(Body("\"stepToman\":1")).StepToman);
        Assert.Equal(
            OperatorMoneyValidation.MaxToman,
            RoundingSettingsService.ParseFullReplace(Body($"\"stepToman\":{OperatorMoneyValidation.MaxToman}")).StepToman);
    }

    [Theory]
    [InlineData("\"Nearest\"")]
    [InlineData("\"Sideways\"")]
    [InlineData("123")]
    [InlineData("null")]
    [InlineData("true")]
    public void parse_bad_direction_invalid_rounding(string token)
        => AssertCode(
            () => RoundingSettingsService.ParseFullReplace(Body($"\"direction\":{token}")),
            StatusCodes.Status400BadRequest,
            "invalid_rounding",
            RoundingMsg,
            "dir_" + token);

    [Theory]
    [InlineData("\"up\"", "Up")]
    [InlineData("\"DOWN\"", "Down")]
    [InlineData("\"Up\"", "Up")]
    [InlineData("\"Down\"", "Down")]
    public void parse_direction_normalizes(string token, string expected)
    {
        var dto = RoundingSettingsService.ParseFullReplace(Body($"\"direction\":{token}"));
        Assert.Equal(expected, dto.Direction);
    }

    [Fact]
    public void parse_non_object_invalid_money()
    {
        AssertCode(() => RoundingSettingsService.ParseFullReplace(El("[]")), StatusCodes.Status400BadRequest, "invalid_money", MoneyMsg, "array");
        AssertCode(() => RoundingSettingsService.ParseFullReplace(El("123")), StatusCodes.Status400BadRequest, "invalid_money", MoneyMsg, "number");
    }

    [Theory]
    [InlineData("true")]
    [InlineData("false")]
    public void parse_strict_bool_accepts_json_bool(string token)
        => Assert.Equal(token == "true", OperatorStrictMoneyJson.ParseStrictBool(El(token)));
}
