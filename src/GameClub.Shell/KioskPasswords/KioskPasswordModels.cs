namespace GameClub.Shell.KioskPasswords;

public enum KioskPasswordDialogStep
{
    Login = 1,
    Credentials = 2,
}

public enum KioskPasswordSectionRole
{
    Manager,
    Operator,
}

public enum KioskPasswordCallerRole
{
    Unknown,
    Manager,
    Owner,
    Operator,
}

public enum KioskPasswordLoginOutcomeKind
{
    SuccessManagerOrOwner,
    RoleDenied,
    InvalidLogin,
    Locked,
    Offline,
    Generic,
}

public sealed class KioskPasswordLoginResult
{
    public KioskPasswordLoginOutcomeKind Kind { get; init; }
    public string? Message { get; init; }
    public string? Username { get; init; }
    public KioskPasswordCallerRole CallerRole { get; init; }
    public bool DiscardCookie { get; init; }
    public bool ClearPasswordField { get; init; }
    public KioskPasswordDialogStep NextStep { get; init; }
}

public sealed class KioskPasswordPutResult
{
    public int StatusCode { get; init; }
    public string? ErrorCode { get; init; }
    public string? ServerMessage { get; init; }
    public bool ReturnToLogin { get; init; }
    public bool ClearAllFields { get; init; }
    public bool MarkSectionSet { get; init; }
    public bool UseChangeButton { get; init; }
    public string? SectionErrorOld { get; init; }
    public string? SectionErrorNew { get; init; }
    public bool ClearOldField { get; init; }
    public bool FocusOldField { get; init; }
    public bool KeepOtherSectionFields { get; init; } = true;
}

public sealed class KioskPasswordSectionUiState
{
    public bool RoleSet { get; set; }
    public bool ShowOldField { get; set; }
    public bool Saving { get; set; }
    public string? Old { get; set; }
    public string? New { get; set; }
    public string? Repeat { get; set; }
    public string? ErrorOld { get; set; }
    public string? ErrorNew { get; set; }
}

public sealed class KioskPasswordDialogModel
{
    public KioskPasswordDialogStep Step { get; set; } = KioskPasswordDialogStep.Login;
    public KioskPasswordCallerRole CallerRole { get; set; }
    public string? SignedInUsername { get; set; }
    public string? LoginError { get; set; }
    public bool HasCookie { get; set; }
    public KioskPasswordSectionUiState Manager { get; } = new();
    public KioskPasswordSectionUiState Operator { get; } = new();
}