using GameClub.Server.Data.Entities;
using GameClub.Server.Kiosk;

namespace GameClub.Server.Tests;

public sealed class KioskFreeUseProcessStartFenceTests
{
    [Fact]
    public void for_report_row_pre_start_last_seen_is_not_live_contact()
    {
        var start = new DateTime(2026, 12, 20, 12, 0, 0, DateTimeKind.Utc);
        var row = new KioskFreeUseEntity
        {
            Id = Guid.NewGuid(),
            StationId = "PC-FU",
            KioskDeviceId = Guid.NewGuid(),
            ActorRole = "operator",
            StartedAtUtc = start.AddMinutes(-10),
            EndedAtUtc = null,
        };
        var view = KioskFreeUseReadModel.ForReportRow(
            row,
            deviceLastContactUtc: start.AddSeconds(-5),
            nowUtc: start.AddSeconds(3),
            processStartedUtc: start);
        Assert.True(view.NoContact);
        Assert.Null(view.LastContactUtc);
    }

    [Fact]
    public void for_report_row_post_start_last_seen_within_180s_is_live()
    {
        var start = new DateTime(2026, 12, 20, 12, 0, 0, DateTimeKind.Utc);
        var row = new KioskFreeUseEntity
        {
            Id = Guid.NewGuid(),
            StationId = "PC-FU",
            KioskDeviceId = Guid.NewGuid(),
            ActorRole = "operator",
            StartedAtUtc = start.AddMinutes(-10),
            EndedAtUtc = null,
        };
        var last = start.AddSeconds(2);
        var view = KioskFreeUseReadModel.ForReportRow(row, last, nowUtc: start.AddSeconds(10), start);
        Assert.False(view.NoContact);
        Assert.Equal(last, view.LastContactUtc);
    }

    [Fact]
    public void for_open_row_signature_unchanged_no_process_start_parameter()
    {
        // N1: OperatorBillService calls ForOpenRow(row, lastContact, nowUtc) — keep 3-arg API.
        var method = typeof(KioskFreeUseReadModel).GetMethod(
            nameof(KioskFreeUseReadModel.ForOpenRow),
            new[] { typeof(KioskFreeUseEntity), typeof(DateTime?), typeof(DateTime) });
        Assert.NotNull(method);
    }
}
