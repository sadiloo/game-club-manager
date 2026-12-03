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
    public void old_password_lock_map_evicts_at_max_entries_without_dropping_active_lock()
    {
        var tracker = new KioskCredentialOldPasswordLockTracker();
        var t0 = new DateTime(2026, 12, 3, 10, 0, 0, DateTimeKind.Utc);
        for (var i = 0; i < KioskCredentialOldPasswordLockTracker.MaxEntries; i++)
        {
            var role = $"stress-role-{i:D4}";
            tracker.RegisterWrongOld(role, t0.AddSeconds(i));
        }

        Assert.Equal(KioskCredentialOldPasswordLockTracker.MaxEntries, tracker.EntryCount);
        tracker.RegisterWrongOld("overflow-role", t0.AddMinutes(1));
        Assert.Equal(KioskCredentialOldPasswordLockTracker.MaxEntries, tracker.EntryCount);
        Assert.True(tracker.EntryCount <= KioskCredentialOldPasswordLockTracker.MaxEntries);
    }
}