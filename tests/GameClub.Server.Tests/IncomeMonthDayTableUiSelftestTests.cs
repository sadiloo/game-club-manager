namespace GameClub.Server.Tests;

public sealed class IncomeMonthDayTableUiSelftestTests
{
    [Fact]
    public async Task im11a_t9_income_month_day_table_jsdom_selftest_ok()
    {
        var r = await NodeScriptRunner.RunScriptAsync(
            NodeScriptRunner.Script("income-month-table-selftest.mjs"), TimeSpan.FromSeconds(60));
        NodeScriptRunner.AssertOk(r, "income-month-table-selftest: ok");
    }
}