using GameClub.Kiosk.Core.Admin;
using Microsoft.AspNetCore.Identity;

namespace GameClub.Kiosk.Core.Tests;

public sealed class KioskPasswordRotationVerifierTests
{
    [Fact]
    public void kio17_verifier_accepts_new_refuses_old_with_hash_made_by_real_password_hasher()
    {
        var oldRow = new KioskCredentialHashRow { Role = "manager" };
        var newRow = new KioskCredentialHashRow { Role = "manager" };
        var hasher = new PasswordHasher<KioskCredentialHashRow>();
        var oldHash = hasher.HashPassword(oldRow, "OldPw111");
        var newHash = hasher.HashPassword(newRow, "NewPw222");

        Assert.True(KioskCredentialVerifier.Verify(newHash, "NewPw222", "manager"));
        Assert.False(KioskCredentialVerifier.Verify(newHash, "OldPw111", "manager"));
        Assert.True(KioskCredentialVerifier.Verify(oldHash, "OldPw111", "manager"));
        Assert.False(KioskCredentialVerifier.Verify(oldHash, "NewPw222", "manager"));
    }
}