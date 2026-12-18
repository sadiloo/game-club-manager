using System.Text.Json;
using GameClub.Server.Operator;
using GameClub.Server.Services;
using Microsoft.AspNetCore.Http;

namespace GameClub.Server.Tests;

public sealed class S51_03_StrictMoneyDomainTests
{
    private const string Q1 = "مبلغ را درست وارد کنید.";

    private static JsonElement El(string json) => JsonDocument.Parse(json).RootElement.Clone();

    private static void AssertInvalidMoney(Action act, string marker)
    {
        var ex = Assert.Throws<ApiException>(act);
        Assert.True(ex.Status == StatusCodes.Status400BadRequest, marker + " status");
        Assert.True(ex.Code == "invalid_money", marker + " code was " + ex.Code);
        Assert.True(ex.Message == Q1, marker + " message was " + ex.Message);
    }

    [Theory]
    [InlineData("\"100\"", "S51_03_RED_STRING_100")]
    [InlineData("\"150,000\"", "S51_03_RED_STRING_GROUPED")]
    public void ParseMoney_rejects_json_string(string json, string marker)
        => AssertInvalidMoney(() => OperatorStrictMoneyJson.ParseMoney(El(json)), marker);

    [Theory]
    [InlineData("10.5", "S51_03_RED_DECIMAL_10_5")]
    [InlineData("10.0", "S51_03_RED_DECIMAL_10_0")]
    [InlineData("1e3", "S51_03_RED_EXPONENT_1e3")]
    public void ParseMoney_rejects_decimal_or_exponent(string json, string marker)
        => AssertInvalidMoney(() => OperatorStrictMoneyJson.ParseMoney(El(json)), marker);

    [Fact]
    public void ParseMoney_rejects_16_digit_positive()
        => AssertInvalidMoney(
            () => OperatorStrictMoneyJson.ParseMoney(El("1000000000000000")),
            "S51_03_RED_16DIGITS");

    [Fact]
    public void ParseMoney_rejects_negative_beyond_MaxToman_magnitude()
        => AssertInvalidMoney(
            () => OperatorStrictMoneyJson.ParseMoney(El("-1000000000000000")),
            "S51_03_RED_NEG_MAXTOMAN");

    [Fact]
    public void ParseMoney_accepts_plus_and_minus_MaxToman()
    {
        Assert.Equal(
            OperatorMoneyValidation.MaxToman,
            OperatorStrictMoneyJson.ParseMoney(El("999999999999999")));
        Assert.Equal(
            -OperatorMoneyValidation.MaxToman,
            OperatorStrictMoneyJson.ParseMoney(El("-999999999999999")));
    }

    [Fact]
    public void ParseMoney_accepts_negative_inside_MaxToman()
        => Assert.Equal(-50_000L, OperatorStrictMoneyJson.ParseMoney(El("-50000")));

    [Theory]
    [InlineData("\"2\"", "S51_03_RED_PLAYERCOUNT_STRING")]
    [InlineData("1.5", "S51_03_RED_PLAYERCOUNT_DECIMAL")]
    [InlineData("1000000000000000", "S51_03_RED_PLAYERCOUNT_16DIGITS")]
    public void ParseCount_rejects_string_decimal_over_digits(string json, string marker)
        => AssertInvalidMoney(() => _ = OperatorStrictMoneyJson.ParseCount(El(json)), marker);

    [Fact]
    public void ParseCount_accepts_plain_integer()
        => Assert.Equal(1, OperatorStrictMoneyJson.ParseCount(El("1")));
}
