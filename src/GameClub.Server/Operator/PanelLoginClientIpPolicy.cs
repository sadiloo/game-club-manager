using GameClub.Server.Data.Entities;

namespace GameClub.Server.Operator;

public sealed record PanelLoginClientIpThresholds(
    int WrongLimit,
    TimeSpan FailureWindow,
    TimeSpan LockDuration)
{
    public static PanelLoginClientIpThresholds FromDefaults() => new(
        PanelLoginLockPolicy.ClientIpWrongLimit,
        PanelLoginLockPolicy.ClientIpFailureWindow,
        TimeSpan.FromMinutes(PanelLoginLockPolicy.ClientIpLockMinutes));

    public static PanelLoginClientIpThresholds FromEntity(PanelLoginIpLockSettingsEntity row) => new(
        row.WrongLimit,
        TimeSpan.FromMinutes(row.FailureWindowMinutes),
        TimeSpan.FromMinutes(row.LockMinutes));
}

/// <summary>In-memory IP lock thresholds; updated when operator settings change.</summary>
public sealed class PanelLoginClientIpPolicyState
{
    private PanelLoginClientIpThresholds _current = PanelLoginClientIpThresholds.FromDefaults();

    public PanelLoginClientIpThresholds Current => _current;

    public void Apply(PanelLoginClientIpThresholds thresholds) => _current = thresholds;

    public void ResetForTests() => Apply(PanelLoginClientIpThresholds.FromDefaults());
}