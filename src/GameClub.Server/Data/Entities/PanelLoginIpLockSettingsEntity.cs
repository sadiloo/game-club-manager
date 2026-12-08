namespace GameClub.Server.Data.Entities;

/// <summary>Branch-wide panel operator client-IP lock thresholds (singleton row id = 1).</summary>
public sealed class PanelLoginIpLockSettingsEntity
{
    public int Id { get; set; } = 1;

    public int WrongLimit { get; set; } = 20;

    public int FailureWindowMinutes { get; set; } = 15;

    public int LockMinutes { get; set; } = 15;
}
