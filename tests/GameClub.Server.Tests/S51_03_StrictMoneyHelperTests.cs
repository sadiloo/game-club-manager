using System.Text.Json;
using GameClub.Server.Operator;
using GameClub.Server.Services;
using Microsoft.AspNetCore.Http;

namespace GameClub.Server.Tests;

/// <summary>No-collection unit tests for S51-03 follow-ups F-2 helpers and F-4 ParsePaymentWires(null).</summary>
public sealed class S51_03_StrictMoneyHelperTests
{
    private const string Q1 = "مبلغ را درست وارد کنید.";
    private const string InvalidRate = "عدد معتبر وارد کنید.";

    private static JsonElement El(string json) => JsonDocument.Parse(json).RootElement.Clone();

    [Fact]
    public void ParseRequiredPcRate_rejects_null_and_undefined()
    {
        var exNull = Assert.Throws<ApiException>(() => OperatorStrictMoneyJson.ParseRequiredPcRate(El("null")));
        Assert.Equal("invalid_money", exNull.Code);
        Assert.Equal(Q1, exNull.Message);

        using var doc = JsonDocument.Parse("{}");
        var missing = default(JsonElement);
        var exUndef = Assert.Throws<ApiException>(() => OperatorStrictMoneyJson.ParseRequiredPcRate(missing));
        Assert.Equal("invalid_money", exUndef.Code);
    }

    [Fact]
    public void ParseRequiredPcRate_rejects_string_80000_as_invalid_money()
    {
        var ex = Assert.Throws<ApiException>(() => OperatorStrictMoneyJson.ParseRequiredPcRate(El("\"80000\"")));
        Assert.Equal(StatusCodes.Status400BadRequest, ex.Status);
        Assert.Equal("invalid_money", ex.Code);
        Assert.Equal(Q1, ex.Message);
    }

    [Fact]
    public void ParseRequiredPcRate_rejects_decimal_as_invalid_money()
    {
        var ex = Assert.Throws<ApiException>(() => OperatorStrictMoneyJson.ParseRequiredPcRate(El("10.5")));
        Assert.Equal("invalid_money", ex.Code);
        Assert.Equal(Q1, ex.Message);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-1")]
    public void ParseRequiredPcRate_rejects_non_positive_as_invalid_rate(string json)
    {
        var ex = Assert.Throws<ApiException>(() => OperatorStrictMoneyJson.ParseRequiredPcRate(El(json)));
        Assert.Equal(StatusCodes.Status400BadRequest, ex.Status);
        Assert.Equal("invalid_rate", ex.Code);
        Assert.Equal(InvalidRate, ex.Message);
    }

    [Fact]
    public void ParseRequiredPcRate_returns_valid_integer()
    {
        Assert.Equal(80_000L, OperatorStrictMoneyJson.ParseRequiredPcRate(El("80000")));
    }

    [Fact]
    public void ParseOptionalPcRate_null_and_undefined_return_null()
    {
        Assert.Null(OperatorStrictMoneyJson.ParseOptionalPcRate(El("null")));
        Assert.Null(OperatorStrictMoneyJson.ParseOptionalPcRate(default));
    }

    [Fact]
    public void ParseOptionalPcRate_string_zero_is_invalid_money()
    {
        var ex = Assert.Throws<ApiException>(() => OperatorStrictMoneyJson.ParseOptionalPcRate(El("\"0\"")));
        Assert.Equal("invalid_money", ex.Code);
        Assert.Equal(Q1, ex.Message);
    }

    [Fact]
    public void ParseOptionalPcRate_numeric_zero_is_invalid_rate()
    {
        var ex = Assert.Throws<ApiException>(() => OperatorStrictMoneyJson.ParseOptionalPcRate(El("0")));
        Assert.Equal("invalid_rate", ex.Code);
        Assert.Equal(InvalidRate, ex.Message);
    }

    [Fact]
    public void ParseOptionalPcRate_returns_valid_integer()
    {
        Assert.Equal(60_000L, OperatorStrictMoneyJson.ParseOptionalPcRate(El("60000")));
    }

    [Fact]
    public void ParsePaymentWires_null_returns_empty_list()
    {
        var empty = OperatorBillService.ParsePaymentWires(Array.Empty<OperatorBillService.PaymentWire>());
        var fromNull = OperatorBillService.ParsePaymentWires(null);
        Assert.NotNull(fromNull);
        Assert.Empty(fromNull);
        Assert.Equal(empty.Count, fromNull.Count);
    }

    [Fact]
    public void ParsePaymentWires_rejects_string_amount_without_db()
    {
        var wires = new[]
        {
            new OperatorBillService.PaymentWire("Cash", El("\"100\""), null, null),
        };
        var ex = Assert.Throws<ApiException>(() => OperatorBillService.ParsePaymentWires(wires));
        Assert.Equal("invalid_money", ex.Code);
        Assert.Equal(Q1, ex.Message);
    }

    [Fact]
    public void ParsePaymentWires_maps_valid_wire_field_for_field()
    {
        var wires = new[]
        {
            new OperatorBillService.PaymentWire("Cash", El("5000"), "card-1", "ref-9"),
        };
        var parsed = OperatorBillService.ParsePaymentWires(wires);
        Assert.Single(parsed);
        Assert.Equal("Cash", parsed[0].Method);
        Assert.Equal(5000L, parsed[0].AmountToman);
        Assert.Equal("card-1", parsed[0].DestinationCardId);
        Assert.Equal("ref-9", parsed[0].Reference);
    }
}
