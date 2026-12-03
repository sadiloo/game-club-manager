using GameClub.Server.Kiosk;
using Xunit;

namespace GameClub.Server.Tests;

public sealed class KioskCredentialOldPasswordLockTrackerTests
{
    [Fact]
    public void kiosk_credential_advisory_lock_id_is_stable_per_role()
    {
        const long expectedNamespace = 0x4B696F736B437264L;
        Assert.Equal(expectedNamespace + 1, KioskCredentialService.RoleAdvisoryLockId("manager"));
        Assert.Equal(expectedNamespace + 2, KioskCredentialService.RoleAdvisoryLockId("operator"));
    }

    [Fact]
    public void old_password_lock_map_evicts_at_256_without_dropping_active_lock()
    {
        const int cap = 256;
        var tracker = new KioskCredentialOldPasswordLockTracker();
        var t0 = new DateTime(2026, 12, 3, 10, 0, 0, DateTimeKind.Utc);
        const string lockedRole = "active-locked-role";
        for (var i = 0; i < KioskCredentialOldPasswordLockTracker.WrongLimit; i++)
        {
            tracker.RegisterWrongOld(lockedRole, t0);
        }

        Assert.True(tracker.IsLocked(lockedRole, t0, out _));
        for (var i = 0; i < cap - 1; i++)
        {
            tracker.RegisterWrongOld($"stress-role-{i:D4}", t0.AddMinutes(1).AddSeconds(i));
        }

        Assert.Equal(cap, tracker.EntryCount);
        tracker.RegisterWrongOld("overflow-role", t0.AddMinutes(2));
        Assert.Equal(cap, tracker.EntryCount);
        Assert.True(tracker.IsLocked(lockedRole, t0.AddMinutes(2), out _));
    }
}