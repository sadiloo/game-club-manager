using GameClub.Server.Operator;

namespace GameClub.Server.Tests;

public sealed class OperatorPinPolicyTests
{
    [Theory]
    [InlineData("ab12", "ab12")]
    [InlineData("Ab9Z", "Ab9Z")]
    [InlineData("۱۲۳۴", "1234")]
    [InlineData("٠٩", "09")]
    public void normalize_keeps_letters_and_maps_persian_arabic_digits(string input, string expected)
    {
        Assert.Equal(expected, OperatorPinPolicy.Normalize(input));
    }

    [Fact]
    public void normalize_does_not_strip_letters_like_legacy_normalize_digits()
    {
        Assert.Equal("ab12", OperatorPinPolicy.Normalize("ab12"));
    }

    [Theory]
    [InlineData("4321", false)]
    [InlineData("abcd", false)]
    [InlineData("1234", true)]
    [InlineData("1111", true)]
    [InlineData("0000", true)]
    [InlineData("aaaa", true)]
    [InlineData("5555", true)]
    [InlineData("aBc9", false)]
    public void weak_pin_matches_cq2(string pin, bool weak)
    {
        Assert.Equal(weak, OperatorPinPolicy.IsWeakPin(pin));
    }

    [Theory]
    [InlineData("abc", "pin_too_short")]
    [InlineData("abcdefghijklmnopqrstuvwxyz1234567", "pin_too_long")]
    [InlineData("ab 12", "pin_invalid_chars")]
    [InlineData("ab!2", "pin_invalid_chars")]
    [InlineData("1234", "pin_weak")]
    public void try_validate_rejects_invalid_and_weak(string pin, string code)
    {
        var pinNorm = OperatorPinPolicy.Normalize(pin);
        Assert.False(OperatorPinPolicy.TryValidateNormalized(pinNorm, out var errorCode));
        Assert.Equal(code, errorCode);
    }

    [Fact]
    public void try_validate_accepts_alphanumeric_pin()
    {
        Assert.True(OperatorPinPolicy.TryValidateNormalized("aBc9", out var code));
        Assert.Null(code);
    }
}
