using GameClub.Billing;
using GameClub.Server.Data.Entities;
using GameClub.Server.Operator;
using GameClub.Server.Services;
using Microsoft.AspNetCore.Http;

namespace GameClub.Server.Tests;

/// <summary>DB-free unit tests for CardToCard destination blank/trim across all BuildPaymentLines branches (ADJ-5).</summary>
public sealed class CardToCardDestinationValidationUnitTests
{
    private const string RequiredCode = "destination_card_required";
    private const string RequiredMessage = "کارت مقصد را انتخاب کنید.";

    private static OperatorBillService.PaymentInput C2c(long amount, string? dest)
        => new("CardToCard", amount, dest, null);

    private static OperatorBillService.PaymentInput Cash(long amount, string? dest = null)
        => new("Cash", amount, dest, null);

    private static AllocationResult AllocC2c(long amount, int index = 0)
        => new(
            IsValid: true,
            ExactNetToman: amount,
            BalanceAppliedToman: 0,
            CounterExactToman: amount,
            RoundingToman: 0,
            PayableToman: amount,
            CounterRemainderByLine: [],
            Shares: [],
            Tenders:
            [
                new TenderResult(index, PaymentMethod.CardToCard, amount, null, 0, 0, true),
            ],
            Errors: [],
            RemainingWallets: []);

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("\t")]
    public void allocation_branch_blank_throws_destination_card_required(string? dest)
    {
        var ex = Assert.Throws<ApiException>(() =>
            CounterPaymentRecording.BuildPaymentLines(
                [C2c(80_000, dest)],
                AllocC2c(80_000),
                Guid.NewGuid(),
                80_000));
        Assert.Equal(StatusCodes.Status400BadRequest, ex.Status);
        Assert.Equal(RequiredCode, ex.Code);
        // Catalog Persian is applied at middleware; unit sees English constructor text.
        Assert.False(string.IsNullOrWhiteSpace(ex.Message));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("\t")]
    public void walk_in_branch_blank_throws_destination_card_required(string? dest)
    {
        var ex = Assert.Throws<ApiException>(() =>
            CounterPaymentRecording.BuildPaymentLines(
                [C2c(80_000, dest)],
                allocation: null,
                customerId: null,
                collectibleToman: 80_000));
        Assert.Equal(StatusCodes.Status400BadRequest, ex.Status);
        Assert.Equal(RequiredCode, ex.Code);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("\t")]
    public void raw_branch_blank_throws_destination_card_required(string? dest)
    {
        var ex = Assert.Throws<ApiException>(() =>
            CounterPaymentRecording.BuildPaymentLines(
                [C2c(80_000, dest)],
                allocation: null,
                customerId: null,
                collectibleToman: null));
        Assert.Equal(StatusCodes.Status400BadRequest, ex.Status);
        Assert.Equal(RequiredCode, ex.Code);
    }

    [Fact]
    public void allocation_branch_padded_id_stores_trimmed()
    {
        var lines = CounterPaymentRecording.BuildPaymentLines(
            [C2c(80_000, " card-a ")],
            AllocC2c(80_000),
            Guid.NewGuid(),
            80_000);
        Assert.Single(lines);
        Assert.Equal(PaymentMethod.CardToCard, lines[0].Method);
        Assert.Equal("card-a", lines[0].DestinationCardId);
        Assert.Equal(PaymentConfirmationStatus.Pending, lines[0].ConfirmationStatus);
    }

    [Fact]
    public void walk_in_branch_padded_id_stores_trimmed()
    {
        var lines = CounterPaymentRecording.BuildPaymentLines(
            [C2c(80_000, " card-a ")],
            allocation: null,
            customerId: null,
            collectibleToman: 80_000);
        Assert.Single(lines);
        Assert.Equal("card-a", lines[0].DestinationCardId);
    }

    [Fact]
    public void raw_branch_padded_id_stores_trimmed()
    {
        var lines = CounterPaymentRecording.BuildPaymentLines(
            [C2c(80_000, " card-a ")],
            allocation: null,
            customerId: null,
            collectibleToman: null);
        Assert.Single(lines);
        Assert.Equal("card-a", lines[0].DestinationCardId);
    }

    [Fact]
    public void case_insensitive_cardtocard_blank_throws_required()
    {
        var ex = Assert.Throws<ApiException>(() =>
            CounterPaymentRecording.BuildPaymentLines(
                [new OperatorBillService.PaymentInput("cardtocard", 80_000, null, null)],
                allocation: null,
                customerId: null,
                collectibleToman: 80_000));
        Assert.Equal(RequiredCode, ex.Code);
    }

    [Fact]
    public void cash_null_destination_does_not_throw_destination_codes()
    {
        var lines = CounterPaymentRecording.BuildPaymentLines(
            [Cash(80_000, null)],
            allocation: null,
            customerId: null,
            collectibleToman: 80_000);
        Assert.Single(lines);
        Assert.Equal(PaymentMethod.Cash, lines[0].Method);
        Assert.Null(lines[0].DestinationCardId);
    }

    [Fact]
    public void cash_bogus_destination_unchanged_no_throw()
    {
        var lines = CounterPaymentRecording.BuildPaymentLines(
            [Cash(80_000, "bogus-no-row")],
            allocation: null,
            customerId: null,
            collectibleToman: 80_000);
        Assert.Single(lines);
        Assert.Equal("bogus-no-row", lines[0].DestinationCardId);
    }

    [Fact]
    public void catalog_locked_persian_for_both_codes()
    {
        Assert.Equal(RequiredMessage, BillingExceptionUserMessages.ForCode(RequiredCode));
        Assert.Equal(
            "کارت مقصد معتبر نیست. کارت دیگری انتخاب کنید.",
            BillingExceptionUserMessages.ForCode("destination_card_invalid"));
    }
}
