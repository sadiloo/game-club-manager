using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using GameClub.Billing;
using GameClub.Server.Data;
using GameClub.Server.Operator;
using GameClub.Server.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace GameClub.Server.Tests;

[Collection("server")]
public sealed class IncomeMonthDayTableApiTests(GameClubWebApplicationFactory factory)
{
    private readonly HttpClient _api = factory.CreateClientWithKey();

    private static readonly string[] AmountNames =
    [
        "playToman",
        "buffetToman",
        "servicesToman",
        "roundingToman",
        "surchargeToman",
        "giftIssuedToman",
        "walletTopUpToman",
        "receivedMoneyToman",
        "receivedCashToman",
        "receivedCardReaderToman",
        "receivedCardToCardToman",
        "pendingCardToCardToman",
    ];

    private async Task<HttpClient> ManagerAsync() => await factory.CreateOperatorClientAsync("manager", "1234");

    private async Task<HttpClient> OpAsync() => await factory.CreateOperatorClientAsync();

    private static async Task BuffetOnlyCashAsync(HttpClient op, long amountToman)
        => await BuffetOnlyPayAsync(op, amountToman, "Cash");

    private static async Task BuffetOnlyPayAsync(
        HttpClient op,
        long amountToman,
        string method,
        string? destinationCardId = null,
        string? reference = null)
    {
        var start = await op.PostAsync("/api/operator/buffet-only/start", null);
        start.EnsureSuccessStatusCode();
        var openSaleId = (await start.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("openSaleId").GetGuid();
        await op.PostAsJsonAsync($"/api/operator/buffet-only/{openSaleId}/lines", new
        {
            catalogItemId = "custom-service",
            customAmountToman = amountToman,
        });
        await op.PostAsync($"/api/operator/buffet-only/{openSaleId}/checkout", null);
        object payment = method == "CardToCard"
            ? new { method, amountToman, destinationCardId, reference = reference ?? "im11a" }
            : new { method, amountToman };
        (await op.PostAsJsonAsync($"/api/operator/buffet-only/{openSaleId}/confirm", new
        {
            payments = new[] { payment },
        })).EnsureSuccessStatusCode();
    }

    private static JsonElement RowForJalaliDay(JsonElement body, int jalaliDay)
    {
        foreach (var row in body.GetProperty("rows").EnumerateArray())
        {
            if (row.GetProperty("jalaliDay").GetInt32() == jalaliDay)
            {
                return row;
            }
        }

        throw new Xunit.Sdk.XunitException($"No row for jalali day {jalaliDay}");
    }

    private static void AssertAllAmountsZero(JsonElement row)
    {
        foreach (var name in AmountNames[..^1])
        {
            Assert.Equal(0, row.GetProperty(name).GetInt64());
        }

        Assert.Equal(0, row.GetProperty("pendingCardToCardToman").GetInt64());
    }

    private static long SumRows(JsonElement body, string field)
    {
        long sum = 0;
        foreach (var row in body.GetProperty("rows").EnumerateArray())
        {
            sum = MoneyMath.CheckedAdd(sum, row.GetProperty(field).GetInt64());
        }

        return sum;
    }

    [Theory]
    [InlineData(1405, 1, 31)]
    [InlineData(1405, 6, 31)]
    [InlineData(1405, 7, 30)]
    [InlineData(1405, 8, 30)]
    [InlineData(1405, 11, 30)]
    [InlineData(1403, 12, 30)]
    [InlineData(1404, 12, 29)]
    [InlineData(1405, 12, 29)]
    public async Task im11a_t1_monthly_days_row_count_matches_jalali_month_length(int year, int month, int expectedDays)
    {
        await S3TestHelpers.ResetAsync(factory);
        var manager = await ManagerAsync();
        var body = await manager.GetFromJsonAsync<JsonElement>(
            $"/api/operator/reports/income/monthly-days?year={year}&month={month}");
        Assert.Equal(expectedDays, body.GetProperty("daysInMonth").GetInt32());
        Assert.Equal(expectedDays, body.GetProperty("rows").GetArrayLength());
    }

    [Fact]
    public async Task im11a_t2_total_equals_sum_of_rows_and_matches_monthly_rollup()
    {
        await S3TestHelpers.ResetAsync(factory);
        var manager = await ManagerAsync();
        var op = await OpAsync();
        await S3TestHelpers.EnableShiftsAsync(manager, false);
        factory.Clock.SetTehran(2026, 11, 7, 12, 0);
        await BuffetOnlyCashAsync(op, 55_000);
        await op.PostAsJsonAsync("/api/operator/shift/close", new
        {
            workingDay = new { year = 2026, month = 11, day = 7 },
            actualCashToman = 55_000L,
            actualCardReaderToman = 0L,
        });

        const int jy = 1405;
        const int jm = 8;
        var monthlyDays = await manager.GetFromJsonAsync<JsonElement>(
            $"/api/operator/reports/income/monthly-days?year={jy}&month={jm}");
        var monthly = await manager.GetFromJsonAsync<JsonElement>(
            $"/api/operator/reports/income/monthly?year={jy}&month={jm}");
        var total = monthlyDays.GetProperty("total");
        foreach (var name in AmountNames[..^1])
        {
            Assert.Equal(SumRows(monthlyDays, name), total.GetProperty(name).GetInt64());
            Assert.Equal(monthly.GetProperty(name).GetInt64(), total.GetProperty(name).GetInt64());
        }

        Assert.Equal(SumRows(monthlyDays, "pendingCardToCardToman"), total.GetProperty("pendingCardToCardToman").GetInt64());
    }

    [Fact]
    public async Task im11a_t3_missing_days_are_zero_rows()
    {
        await S3TestHelpers.ResetAsync(factory);
        var manager = await ManagerAsync();
        var op = await OpAsync();
        await S3TestHelpers.EnableShiftsAsync(manager, false);
        factory.Clock.SetTehran(2026, 11, 7, 12, 0);
        await BuffetOnlyCashAsync(op, 10_000);
        await op.PostAsJsonAsync("/api/operator/shift/close", new
        {
            workingDay = new { year = 2026, month = 11, day = 7 },
            actualCashToman = 10_000L,
            actualCardReaderToman = 0L,
        });

        var body = await manager.GetFromJsonAsync<JsonElement>(
            "/api/operator/reports/income/monthly-days?year=1405&month=8");
        Assert.Equal(10_000, RowForJalaliDay(body, 16).GetProperty("receivedMoneyToman").GetInt64());
        AssertAllAmountsZero(RowForJalaliDay(body, 1));
        var g1 = JalaliCalendar.ToGregorian(1405, 8, 1);
        var wd1 = RowForJalaliDay(body, 1).GetProperty("workingDay");
        Assert.Equal(g1.Year, wd1.GetProperty("year").GetInt32());
        Assert.Equal(g1.Month, wd1.GetProperty("month").GetInt32());
        Assert.Equal(g1.Day, wd1.GetProperty("day").GetInt32());
    }

    [Fact]
    public async Task im11a_t3_empty_month_all_zero_rows_and_total()
    {
        await S3TestHelpers.ResetAsync(factory);
        var manager = await ManagerAsync();
        var body = await manager.GetFromJsonAsync<JsonElement>(
            "/api/operator/reports/income/monthly-days?year=1405&month=8");
        foreach (var row in body.GetProperty("rows").EnumerateArray())
        {
            AssertAllAmountsZero(row);
            Assert.True(row.TryGetProperty("workingDay", out var wd));
            Assert.True(wd.TryGetProperty("year", out _));
        }

        var total = body.GetProperty("total");
        foreach (var name in AmountNames)
        {
            Assert.Equal(0, total.GetProperty(name).GetInt64());
        }
    }

    [Fact]
    public async Task im11a_t4_day_1405_08_16_hand_oracle_cash_and_reader()
    {
        await S3TestHelpers.ResetAsync(factory);
        var manager = await ManagerAsync();
        var op = await OpAsync();
        await S3TestHelpers.EnableShiftsAsync(manager, false);
        factory.Clock.SetTehran(2026, 11, 7, 14, 0);
        await BuffetOnlyCashAsync(op, 60_000);
        await BuffetOnlyPayAsync(op, 40_000, "CardReader");
        await op.PostAsJsonAsync("/api/operator/shift/close", new
        {
            workingDay = new { year = 2026, month = 11, day = 7 },
            actualCashToman = 60_000L,
            actualCardReaderToman = 40_000L,
        });

        var body = await manager.GetFromJsonAsync<JsonElement>(
            "/api/operator/reports/income/monthly-days?year=1405&month=8");
        var row16 = RowForJalaliDay(body, 16);
        Assert.Equal(100_000, row16.GetProperty("receivedMoneyToman").GetInt64());
        Assert.Equal(60_000, row16.GetProperty("receivedCashToman").GetInt64());
        Assert.Equal(40_000, row16.GetProperty("receivedCardReaderToman").GetInt64());
        for (var d = 1; d <= 30; d++)
        {
            if (d == 16)
            {
                continue;
            }

            AssertAllAmountsZero(RowForJalaliDay(body, d));
        }
    }

    [Fact]
    public async Task im11a_t5_pending_c2c_invoice_column_lifecycle_and_wallet_exclusion()
    {
        await S3TestHelpers.ResetAsync(factory);
        var manager = await ManagerAsync();
        var op = await OpAsync();
        await manager.PutAsJsonAsync("/api/operator/destination-cards/im11a-card", new { label = "IM11A" });
        await S3TestHelpers.EnableShiftsAsync(manager, false);
        factory.Clock.SetTehran(2026, 11, 7, 13, 0);
        await BuffetOnlyPayAsync(op, 40_000, "CardToCard", "im11a-card");
        long confirmedLineId;
        using (var scope = factory.Services.CreateScope())
        {
            confirmedLineId = await scope.ServiceProvider.GetRequiredService<AppDbContext>()
                .PaymentLines.Select(p => p.Id).SingleAsync();
        }

        await op.PostAsync($"/api/operator/payments/{confirmedLineId}/confirm", null);
        await BuffetOnlyPayAsync(op, 20_000, "CardToCard", "im11a-card");

        var customer = (await op.PostAsJsonAsync("/api/operator/customers", new { name = "wallet-excl", mobile = "09129991111" }))
            .EnsureSuccessStatusCode();
        var customerId = (await customer.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        (await op.PostAsJsonAsync($"/api/operator/members/customers/{customerId}/wallet/top-up", new
        {
            method = "CardToCard",
            amountToman = 15_000L,
            destinationCardId = "im11a-card",
            commandId = Guid.NewGuid(),
        })).EnsureSuccessStatusCode();

        await op.PostAsJsonAsync("/api/operator/shift/close", new
        {
            workingDay = new { year = 2026, month = 11, day = 7 },
            actualCashToman = 0L,
            actualCardReaderToman = 0L,
        });

        var body = await manager.GetFromJsonAsync<JsonElement>(
            "/api/operator/reports/income/monthly-days?year=1405&month=8");
        var row16 = RowForJalaliDay(body, 16);
        Assert.Equal(40_000, row16.GetProperty("receivedCardToCardToman").GetInt64());
        Assert.Equal(20_000, row16.GetProperty("pendingCardToCardToman").GetInt64());
        Assert.Equal(40_000, row16.GetProperty("receivedMoneyToman").GetInt64());
        Assert.Equal(20_000, body.GetProperty("total").GetProperty("pendingCardToCardToman").GetInt64());
    }

    [Fact]
    public async Task im11a_t5b_shifts_off_picked_working_day_and_open_income_absent()
    {
        await S3TestHelpers.ResetAsync(factory);
        var manager = await ManagerAsync();
        var op = await OpAsync();
        await S3TestHelpers.EnableShiftsAsync(manager, false);
        factory.Clock.SetTehran(2026, 11, 7, 14, 0);
        await S3TestHelpers.RegisterConsole(_api, op, "PS5-IM11B", 1);
        var sessionId = await S3TestHelpers.StartSession(_api, "PS5-IM11B", 1);
        factory.Clock.SetTehran(2026, 11, 7, 15, 0);
        await op.PostAsync($"/api/operator/sessions/{sessionId}/bill/open", null);
        await op.PostAsJsonAsync("/api/operator/shift/close", new
        {
            workingDay = new { year = 2026, month = 11, day = 7 },
            actualCashToman = 0L,
            actualCardReaderToman = 0L,
        });

        var body = await manager.GetFromJsonAsync<JsonElement>(
            "/api/operator/reports/income/monthly-days?year=1405&month=8");
        AssertAllAmountsZero(RowForJalaliDay(body, 16));
        Assert.Equal(0, body.GetProperty("total").GetProperty("receivedMoneyToman").GetInt64());
    }

    [Fact]
    public async Task im11a_t5b_shifts_on_picked_working_day_and_open_income_absent()
    {
        await S3TestHelpers.ResetAsync(factory);
        var manager = await ManagerAsync();
        var op = await OpAsync();
        await S3TestHelpers.EnableShiftsAsync(manager, true);
        await S3TestHelpers.RegisterConsole(_api, op, "PS5-IM11C", 1);
        await S3TestHelpers.OpenShiftAsync(op, 0);
        factory.Clock.SetTehran(2026, 11, 7, 14, 0);
        var sessionId = await S3TestHelpers.StartSession(_api, "PS5-IM11C", 1);
        factory.Clock.SetTehran(2026, 11, 7, 15, 0);
        await op.PostAsync($"/api/operator/sessions/{sessionId}/bill/open", null);
        await op.PostAsJsonAsync("/api/operator/shift/close", new
        {
            workingDay = new { year = 2026, month = 11, day = 7 },
            actualCashToman = 0L,
            actualCardReaderToman = 0L,
        });

        var body = await manager.GetFromJsonAsync<JsonElement>(
            "/api/operator/reports/income/monthly-days?year=1405&month=8");
        AssertAllAmountsZero(RowForJalaliDay(body, 16));
    }

    [Fact]
    public async Task im11a_t5c_shifts_off_duplicate_close_merges_one_row()
    {
        await S3TestHelpers.ResetAsync(factory);
        var manager = await ManagerAsync();
        var op = await OpAsync();
        await S3TestHelpers.EnableShiftsAsync(manager, false);
        factory.Clock.SetTehran(2026, 11, 7, 14, 0);
        await BuffetOnlyCashAsync(op, 20_000);
        await op.PostAsJsonAsync("/api/operator/shift/close", new
        {
            workingDay = new { year = 2026, month = 11, day = 7 },
            actualCashToman = 20_000L,
            actualCardReaderToman = 0L,
        });
        factory.Clock.SetTehran(2026, 11, 7, 16, 0);
        await BuffetOnlyCashAsync(op, 30_000);
        await op.PostAsJsonAsync("/api/operator/shift/close", new
        {
            workingDay = new { year = 2026, month = 11, day = 7 },
            actualCashToman = 30_000L,
            actualCardReaderToman = 0L,
        });

        var body = await manager.GetFromJsonAsync<JsonElement>(
            "/api/operator/reports/income/monthly-days?year=1405&month=8");
        var row16 = RowForJalaliDay(body, 16);
        Assert.Equal(50_000, row16.GetProperty("receivedMoneyToman").GetInt64());
        Assert.Equal(1, body.GetProperty("rows").EnumerateArray().Count(r =>
            r.GetProperty("receivedMoneyToman").GetInt64() > 0));
    }

    [Fact]
    public async Task im11a_t5c_shifts_on_duplicate_close_merges_one_row()
    {
        await S3TestHelpers.ResetAsync(factory);
        var manager = await ManagerAsync();
        var op = await OpAsync();
        await S3TestHelpers.EnableShiftsAsync(manager, true);
        await S3TestHelpers.OpenShiftAsync(op, 0);
        factory.Clock.SetTehran(2026, 11, 7, 14, 0);
        await BuffetOnlyCashAsync(op, 25_000);
        await op.PostAsJsonAsync("/api/operator/shift/close", new
        {
            workingDay = new { year = 2026, month = 11, day = 7 },
            actualCashToman = 25_000L,
            actualCardReaderToman = 0L,
        });
        await S3TestHelpers.OpenShiftAsync(op, 0);
        factory.Clock.SetTehran(2026, 11, 7, 16, 0);
        await BuffetOnlyCashAsync(op, 35_000);
        await op.PostAsJsonAsync("/api/operator/shift/close", new
        {
            workingDay = new { year = 2026, month = 11, day = 7 },
            actualCashToman = 35_000L,
            actualCardReaderToman = 0L,
        });

        var body = await manager.GetFromJsonAsync<JsonElement>(
            "/api/operator/reports/income/monthly-days?year=1405&month=8");
        Assert.Equal(60_000, RowForJalaliDay(body, 16).GetProperty("receivedMoneyToman").GetInt64());
    }

    [Fact]
    public async Task im11a_t6_operator_token_returns_403()
    {
        await S3TestHelpers.ResetAsync(factory);
        var op = await OpAsync();
        var response = await op.GetAsync("/api/operator/reports/income/monthly-days?year=1405&month=8");
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task im11a_t6_no_token_matches_income_monthly_status()
    {
        var anon = factory.CreateClient();
        var monthly = await anon.GetAsync("/api/operator/reports/income/monthly?year=1405&month=8");
        var monthlyDays = await anon.GetAsync("/api/operator/reports/income/monthly-days?year=1405&month=8");
        Assert.Equal(monthly.StatusCode, monthlyDays.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, monthlyDays.StatusCode);
        Assert.NotEqual(HttpStatusCode.NotFound, monthlyDays.StatusCode);
    }

    [Fact]
    public async Task im11a_t13_monthly_days_response_includes_monthly_income_rollup()
    {
        await S3TestHelpers.ResetAsync(factory);
        var manager = await ManagerAsync();
        var body = await manager.GetFromJsonAsync<JsonElement>(
            "/api/operator/reports/income/monthly-days?year=1405&month=8");
        Assert.True(body.TryGetProperty("monthlyIncome", out var monthlyIncome));
        Assert.Equal(
            body.GetProperty("total").GetProperty("receivedMoneyToman").GetInt64(),
            monthlyIncome.GetProperty("receivedMoneyToman").GetInt64());
    }

    [Theory]
    [InlineData("manager", "1234")]
    [InlineData("owner", "5678")]
    public async Task im11a_t6_manager_and_owner_return_200(string user, string pin)
    {
        await S3TestHelpers.ResetAsync(factory);
        var client = await factory.CreateOperatorClientAsync(user, pin);
        var response = await client.GetAsync("/api/operator/reports/income/monthly-days?year=1405&month=8");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Theory]
    [InlineData(9378, 10)]
    public async Task im11a_t12_extreme_jalali_year_month_returns_400_not_500(int year, int month)
    {
        await S3TestHelpers.ResetAsync(factory);
        var manager = await ManagerAsync();
        var response = await manager.GetAsync($"/api/operator/reports/income/monthly-days?year={year}&month={month}");
        Assert.NotEqual(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var json = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("invalid_month", json.GetProperty("code").GetString());
    }

    [Theory]
    [InlineData(1405, 0)]
    [InlineData(1405, 13)]
    [InlineData(100_000, 6)]
    public async Task im11a_t6_invalid_month_returns_400_invalid_month(int year, int month)
    {
        await S3TestHelpers.ResetAsync(factory);
        var manager = await ManagerAsync();
        var response = await manager.GetAsync($"/api/operator/reports/income/monthly-days?year={year}&month={month}");
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var json = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("invalid_month", json.GetProperty("code").GetString());
        Assert.Equal("ماه نامعتبر است", json.GetProperty("message").GetString());
    }

    [Theory]
    [InlineData(1405, 0)]
    [InlineData(1405, 13)]
    public async Task im11a_t6_operator_invalid_month_returns_403_before_validation(int year, int month)
    {
        await S3TestHelpers.ResetAsync(factory);
        var op = await OpAsync();
        var response = await op.GetAsync($"/api/operator/reports/income/monthly-days?year={year}&month={month}");
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task im11a_t11_confirm_interleaved_between_reads_keeps_received_plus_pending_invariant()
    {
        const long confirmedToman = 295_000;
        const long pendingToman = 5_000;
        const long invariant = confirmedToman + pendingToman;

        await S3TestHelpers.ResetAsync(factory);
        var buildBarrier = factory.Services.GetRequiredService<IncomeMonthDayBuildBarrierGate>();
        var buildReachedBarrier = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseBuild = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        buildBarrier.AfterMonthlyBeforePending = async _ =>
        {
            buildReachedBarrier.SetResult();
            await releaseBuild.Task;
        };

        try
        {
            var manager = await ManagerAsync();
            var op = await OpAsync();
            await manager.PutAsJsonAsync("/api/operator/destination-cards/im11a-card", new { label = "IM11A" });
            await S3TestHelpers.EnableShiftsAsync(manager, false);
            factory.Clock.SetTehran(2026, 11, 7, 13, 0);
            await BuffetOnlyPayAsync(op, confirmedToman, "CardToCard", "im11a-card", "im11a-t11-confirmed");
            long confirmedLineId;
            using (var scope = factory.Services.CreateScope())
            {
                confirmedLineId = await scope.ServiceProvider.GetRequiredService<AppDbContext>()
                    .PaymentLines.Where(p => p.Reference == "im11a-t11-confirmed").Select(p => p.Id).SingleAsync();
            }

            await op.PostAsync($"/api/operator/payments/{confirmedLineId}/confirm", null);
            await BuffetOnlyPayAsync(op, pendingToman, "CardToCard", "im11a-card", "im11a-t11-pending");
            long pendingLineId;
            using (var scope = factory.Services.CreateScope())
            {
                pendingLineId = await scope.ServiceProvider.GetRequiredService<AppDbContext>()
                    .PaymentLines.Where(p => p.Reference == "im11a-t11-pending").Select(p => p.Id).SingleAsync();
            }

            await op.PostAsJsonAsync("/api/operator/shift/close", new
            {
                workingDay = new { year = 2026, month = 11, day = 7 },
                actualCashToman = 0L,
                actualCardReaderToman = 0L,
            });

            var buildTask = manager.GetFromJsonAsync<JsonElement>(
                "/api/operator/reports/income/monthly-days?year=1405&month=8");
            await buildReachedBarrier.Task;
            await op.PostAsync($"/api/operator/payments/{pendingLineId}/confirm", null);
            releaseBuild.SetResult();
            var body = await buildTask;

            var total = body.GetProperty("total");
            var receivedPlusPending = MoneyMath.CheckedAdd(
                total.GetProperty("receivedCardToCardToman").GetInt64(),
                total.GetProperty("pendingCardToCardToman").GetInt64());
            Assert.Equal(invariant, receivedPlusPending);

            var row16 = RowForJalaliDay(body, 16);
            var rowSum = MoneyMath.CheckedAdd(
                row16.GetProperty("receivedCardToCardToman").GetInt64(),
                row16.GetProperty("pendingCardToCardToman").GetInt64());
            Assert.Equal(invariant, rowSum);
        }
        finally
        {
            buildBarrier.AfterMonthlyBeforePending = null;
        }
    }

    [Fact]
    public async Task im11a_t16_first_and_last_jalali_day_settled_and_pending_c2c_invoice_matrix()
    {
        const long day1Settled = 40_000;
        const long day1Pending = 20_000;
        const long day30Settled = 40_000;
        const long day30Pending = 20_000;
        const long totalPending = day1Pending + day30Pending;

        await S3TestHelpers.ResetAsync(factory);
        var manager = await ManagerAsync();
        var op = await OpAsync();
        await manager.PutAsJsonAsync("/api/operator/destination-cards/im11a-card", new { label = "IM11A" });
        await S3TestHelpers.EnableShiftsAsync(manager, false);
        await SeedC2cInvoiceDayAsync(op, 2026, 10, 23, day1Settled, day1Pending, "t16d1p");
        factory.Clock.SetTehran(2026, 11, 8, 13, 0);
        await SeedC2cInvoiceDayAsync(op, 2026, 11, 21, day30Settled, day30Pending, "t16d30p");

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var settledLine = await db.PaymentLines.AsNoTracking()
                .SingleAsync(p => p.Reference == "t16d1p-settled");
            Assert.Equal(PaymentConfirmationStatus.Settled, settledLine.ConfirmationStatus);
        }

        var body = await manager.GetFromJsonAsync<JsonElement>(
            "/api/operator/reports/income/monthly-days?year=1405&month=8");
        Assert.Equal(30, body.GetProperty("daysInMonth").GetInt32());
        for (var d = 1; d <= 30; d++)
        {
            var row = RowForJalaliDay(body, d);
            if (d == 1)
            {
                Assert.Equal(day1Settled, row.GetProperty("receivedCardToCardToman").GetInt64());
                Assert.Equal(day1Pending, row.GetProperty("pendingCardToCardToman").GetInt64());
                Assert.Equal(day1Settled, row.GetProperty("receivedMoneyToman").GetInt64());
            }
            else if (d == 30)
            {
                Assert.Equal(day30Settled, row.GetProperty("receivedCardToCardToman").GetInt64());
                Assert.Equal(day30Pending, row.GetProperty("pendingCardToCardToman").GetInt64());
                Assert.Equal(day30Settled, row.GetProperty("receivedMoneyToman").GetInt64());
            }
            else
            {
                Assert.Equal(0, row.GetProperty("pendingCardToCardToman").GetInt64());
                Assert.Equal(0, row.GetProperty("receivedCardToCardToman").GetInt64());
            }
        }

        var total = body.GetProperty("total");
        Assert.Equal(totalPending, total.GetProperty("pendingCardToCardToman").GetInt64());
        Assert.Equal(day1Settled + day30Settled, total.GetProperty("receivedCardToCardToman").GetInt64());
        Assert.Equal(totalPending, SumRows(body, "pendingCardToCardToman"));
        Assert.Equal(day1Settled + day30Settled, SumRows(body, "receivedCardToCardToman"));
    }

    private static async Task SetPaymentLineConfirmationStatusAsync(
        GameClubWebApplicationFactory factory,
        string reference,
        PaymentConfirmationStatus status)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var line = await db.PaymentLines.SingleAsync(p => p.Reference == reference);
        line.ConfirmationStatus = status;
        await db.SaveChangesAsync();
    }

    private async Task SeedC2cInvoiceDayAsync(
        HttpClient op,
        int workingYear,
        int workingMonth,
        int workingDay,
        long settledToman,
        long pendingToman,
        string pendingReference)
    {
        factory.Clock.SetTehran(2026, 11, 7, 13, 0);
        await BuffetOnlyPayAsync(op, settledToman, "CardToCard", "im11a-card", pendingReference + "-settled");
        await SetPaymentLineConfirmationStatusAsync(factory, pendingReference + "-settled", PaymentConfirmationStatus.Settled);
        if (pendingToman > 0)
        {
            await BuffetOnlyPayAsync(op, pendingToman, "CardToCard", "im11a-card", "im11a");
        }

        (await op.PostAsJsonAsync("/api/operator/shift/close", new
        {
            workingDay = new { year = workingYear, month = workingMonth, day = workingDay },
            actualCashToman = 0L,
            actualCardReaderToman = 0L,
        })).EnsureSuccessStatusCode();
    }

    [Theory]
    [InlineData(2026, 10, 22, 1405, 7, 30)]
    [InlineData(2026, 10, 23, 1405, 8, 1)]
    [InlineData(2026, 11, 21, 1405, 8, 30)]
    [InlineData(2026, 11, 22, 1405, 9, 1)]
    [InlineData(2026, 3, 20, 1404, 12, 29)]
    [InlineData(2026, 3, 21, 1405, 1, 1)]
    [InlineData(2025, 3, 20, 1403, 12, 30)]
    [InlineData(2027, 3, 20, 1405, 12, 29)]
    [InlineData(2027, 3, 21, 1406, 1, 1)]
    public async Task im11a_t7_working_day_maps_to_correct_jalali_row_in_month(
        int gy, int gm, int gd, int jy, int jm, int expectedJd)
    {
        await S3TestHelpers.ResetAsync(factory);
        var manager = await ManagerAsync();
        var op = await OpAsync();
        await S3TestHelpers.EnableShiftsAsync(manager, false);
        factory.Clock.SetTehran(gy, gm, gd, 12, 0);
        const long amount = 10_000;
        await BuffetOnlyCashAsync(op, amount);
        await op.PostAsJsonAsync("/api/operator/shift/close", new
        {
            workingDay = new { year = gy, month = gm, day = gd },
            actualCashToman = amount,
            actualCardReaderToman = 0L,
        });

        var body = await manager.GetFromJsonAsync<JsonElement>(
            $"/api/operator/reports/income/monthly-days?year={jy}&month={jm}");
        var row = RowForJalaliDay(body, expectedJd);
        var wd = row.GetProperty("workingDay");
        Assert.Equal(gy, wd.GetProperty("year").GetInt32());
        Assert.Equal(gm, wd.GetProperty("month").GetInt32());
        Assert.Equal(gd, wd.GetProperty("day").GetInt32());
        Assert.Equal(10_000, row.GetProperty("receivedMoneyToman").GetInt64());
    }

    [Fact]
    public async Task im11a_t7_two_closes_same_picked_working_day_land_on_one_row()
    {
        await S3TestHelpers.ResetAsync(factory);
        var manager = await ManagerAsync();
        var op = await OpAsync();
        await S3TestHelpers.EnableShiftsAsync(manager, false);
        factory.Clock.SetTehran(2026, 11, 7, 23, 50);
        await BuffetOnlyCashAsync(op, 10_000);
        await op.PostAsJsonAsync("/api/operator/shift/close", new
        {
            workingDay = new { year = 2026, month = 11, day = 7 },
            actualCashToman = 10_000L,
            actualCardReaderToman = 0L,
        });
        factory.Clock.SetTehran(2026, 11, 8, 0, 10);
        await BuffetOnlyCashAsync(op, 15_000);
        await op.PostAsJsonAsync("/api/operator/shift/close", new
        {
            workingDay = new { year = 2026, month = 11, day = 7 },
            actualCashToman = 15_000L,
            actualCardReaderToman = 0L,
        });

        var body = await manager.GetFromJsonAsync<JsonElement>(
            "/api/operator/reports/income/monthly-days?year=1405&month=8");
        Assert.Equal(25_000, RowForJalaliDay(body, 16).GetProperty("receivedMoneyToman").GetInt64());
        Assert.Equal(1, body.GetProperty("rows").EnumerateArray().Count(r =>
            r.GetProperty("receivedCashToman").GetInt64() > 0));
    }

    [Fact]
    public async Task im11a_t8_row_matches_income_daily_per_seeded_day()
    {
        await S3TestHelpers.ResetAsync(factory);
        var manager = await ManagerAsync();
        var op = await OpAsync();
        await S3TestHelpers.EnableShiftsAsync(manager, false);
        factory.Clock.SetTehran(2026, 11, 7, 12, 0);
        await BuffetOnlyCashAsync(op, 55_000);
        await op.PostAsJsonAsync("/api/operator/shift/close", new
        {
            workingDay = new { year = 2026, month = 11, day = 7 },
            actualCashToman = 55_000L,
            actualCardReaderToman = 0L,
        });

        var daily = await manager.GetFromJsonAsync<JsonElement>(
            "/api/operator/reports/income/daily?year=2026&month=11&day=7");
        var body = await manager.GetFromJsonAsync<JsonElement>(
            "/api/operator/reports/income/monthly-days?year=1405&month=8");
        var row = RowForJalaliDay(body, 16);
        foreach (var name in AmountNames[..^1])
        {
            Assert.Equal(daily.GetProperty(name).GetInt64(), row.GetProperty(name).GetInt64());
        }
    }

    [Fact]
    public async Task im11a_t10a_voided_invoice_excluded_from_month_day_row()
    {
        await S3TestHelpers.ResetAsync(factory);
        var manager = await ManagerAsync();
        var op = await OpAsync();
        await manager.PutAsJsonAsync("/api/operator/destination-cards/im11a-card", new { label = "IM11A" });
        await S3TestHelpers.EnableShiftsAsync(manager, false);
        factory.Clock.SetTehran(2026, 11, 7, 13, 0);
        await BuffetOnlyPayAsync(op, 40_000, "CardToCard", "im11a-card");
        long confirmedLineId;
        using (var scope = factory.Services.CreateScope())
        {
            confirmedLineId = await scope.ServiceProvider.GetRequiredService<AppDbContext>()
                .PaymentLines.Select(p => p.Id).SingleAsync();
        }

        await op.PostAsync($"/api/operator/payments/{confirmedLineId}/confirm", null);
        var issuedUtc = factory.Clock.UtcNow.UtcDateTime;
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var voided = new InvoiceEntity
            {
                Id = Guid.NewGuid(),
                Number = 9_100_000_020,
                Status = "void",
                IssuedAtUtc = issuedUtc,
                BilledToUtc = issuedUtc,
                WorkingDayYear = 2026,
                WorkingDayMonth = 11,
                WorkingDayDay = 7,
                BuffetGrossToman = 11_000,
                CollectibleToman = 11_000,
            };
            db.Invoices.Add(voided);
            db.PaymentLines.Add(new PaymentLineEntity
            {
                InvoiceId = voided.Id,
                Method = PaymentMethod.CardToCard,
                ConfirmationStatus = PaymentConfirmationStatus.Pending,
                AmountToman = 11_000,
                DestinationCardId = "im11a-card",
                Reference = "im11a-t10a-void-pending",
            });
            await db.SaveChangesAsync();
        }

        factory.Clock.SetTehran(2026, 11, 7, 13, 45);
        await BuffetOnlyPayAsync(op, 20_000, "CardToCard", "im11a-card", "im11a-t10a-pending");

        await op.PostAsJsonAsync("/api/operator/shift/close", new
        {
            workingDay = new { year = 2026, month = 11, day = 7 },
            actualCashToman = 0L,
            actualCardReaderToman = 0L,
        });

        var body = await manager.GetFromJsonAsync<JsonElement>(
            "/api/operator/reports/income/monthly-days?year=1405&month=8");
        var row16 = RowForJalaliDay(body, 16);
        Assert.Equal(40_000, row16.GetProperty("receivedCardToCardToman").GetInt64());
        Assert.Equal(40_000, row16.GetProperty("receivedMoneyToman").GetInt64());
        Assert.Equal(20_000, row16.GetProperty("pendingCardToCardToman").GetInt64());
        Assert.Equal(20_000, body.GetProperty("total").GetProperty("pendingCardToCardToman").GetInt64());
    }

    [Fact]
    public async Task im11a_t10b_pending_outside_jalali_month_excluded_from_month_pending()
    {
        await S3TestHelpers.ResetAsync(factory);
        var manager = await ManagerAsync();
        await manager.PutAsJsonAsync("/api/operator/destination-cards/im11a-card", new { label = "IM11A" });
        factory.Clock.SetTehran(2026, 11, 7, 12, 0);
        var issuedUtc = factory.Clock.UtcNow.UtcDateTime;
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var inMonth = new InvoiceEntity
            {
                Id = Guid.NewGuid(),
                Number = 9_100_000_011,
                Status = "confirmed",
                IssuedAtUtc = issuedUtc,
                BilledToUtc = issuedUtc,
                WorkingDayYear = 2026,
                WorkingDayMonth = 11,
                WorkingDayDay = 7,
                BuffetGrossToman = 18_000,
                CollectibleToman = 18_000,
            };
            var stray = new InvoiceEntity
            {
                Id = Guid.NewGuid(),
                Number = 9_100_000_010,
                Status = "confirmed",
                IssuedAtUtc = issuedUtc,
                BilledToUtc = issuedUtc,
                WorkingDayYear = 2026,
                WorkingDayMonth = 10,
                WorkingDayDay = 22,
                BuffetGrossToman = 50_000,
                CollectibleToman = 50_000,
            };
            db.Invoices.Add(inMonth);
            db.Invoices.Add(stray);
            db.PaymentLines.Add(new PaymentLineEntity
            {
                InvoiceId = inMonth.Id,
                Method = PaymentMethod.CardToCard,
                ConfirmationStatus = PaymentConfirmationStatus.Pending,
                AmountToman = 18_000,
                DestinationCardId = "im11a-card",
                Reference = "im11a-t10b-in",
            });
            db.PaymentLines.Add(new PaymentLineEntity
            {
                InvoiceId = stray.Id,
                Method = PaymentMethod.CardToCard,
                ConfirmationStatus = PaymentConfirmationStatus.Pending,
                AmountToman = 50_000,
                DestinationCardId = "im11a-card",
                Reference = "im11a-t10b-stray",
            });
            await db.SaveChangesAsync();
        }

        var body = await manager.GetFromJsonAsync<JsonElement>(
            "/api/operator/reports/income/monthly-days?year=1405&month=8");
        Assert.Equal(18_000, RowForJalaliDay(body, 16).GetProperty("pendingCardToCardToman").GetInt64());
        Assert.Equal(18_000, body.GetProperty("total").GetProperty("pendingCardToCardToman").GetInt64());
    }
}