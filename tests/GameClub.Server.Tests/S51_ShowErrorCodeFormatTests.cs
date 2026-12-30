using GameClub.Server.Operator;

namespace GameClub.Server.Tests;

/// <summary>C2/C3/C7 display helper — no HTTP host (plan domain format).</summary>
public sealed class S51_ShowErrorCodeFormatTests
{
    private const string ApprovedMessage = "این ایستگاه الان نمی‌تواند جلسه بگیرد.";
    private const string ApprovedCode = "station_busy";
    private const string ApprovedOn =
        "این ایستگاه الان نمی‌تواند جلسه بگیرد. (کد: station_busy)";

    [Fact]
    public void format_off_returns_message_byte_identical()
    {
        var actual = OperatorErrorDisplay.Format(ApprovedMessage, ApprovedCode, settingOn: false);
        Assert.Equal(ApprovedMessage, actual);
    }

    [Fact]
    public void format_on_approved_example_byte_exact()
    {
        var actual = OperatorErrorDisplay.Format(ApprovedMessage, ApprovedCode, settingOn: true);
        Assert.Equal(ApprovedOn, actual);
    }

    [Fact]
    public void format_on_missing_code_returns_message_only_c7()
    {
        Assert.Equal(ApprovedMessage, OperatorErrorDisplay.Format(ApprovedMessage, null, settingOn: true));
        Assert.Equal(ApprovedMessage, OperatorErrorDisplay.Format(ApprovedMessage, "", settingOn: true));
        Assert.Equal(ApprovedMessage, OperatorErrorDisplay.Format(ApprovedMessage, "   ", settingOn: true));
    }
}
