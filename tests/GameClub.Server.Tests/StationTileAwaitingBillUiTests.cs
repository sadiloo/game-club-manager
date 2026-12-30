namespace GameClub.Server.Tests;

public sealed class StationTileAwaitingBillUiTests
{
    [Fact]
    public async Task station_tile_awaiting_bill_jsdom_selftest_ok()
    {
        var r = await NodeScriptRunner.RunScriptAsync(
            NodeScriptRunner.Script("station-tile-awaiting-bill-selftest.mjs"),
            TimeSpan.FromSeconds(60));
        NodeScriptRunner.AssertOk(r, "station-tile-awaiting-bill-selftest: ok");
    }
}
