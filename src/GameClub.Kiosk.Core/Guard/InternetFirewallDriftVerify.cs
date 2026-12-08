namespace GameClub.Kiosk.Core.Guard;

/// <summary>Post-repair verification via the same capture JSON + compare model as drift detection.</summary>
public static class InternetFirewallDriftVerify
{
    public static bool TryVerifyCaptureMatchesDesired(
        string captureStdout,
        IReadOnlyList<InternetFirewallOffRuleSnapshot> desiredRules,
        out string failureOutcome)
    {
        failureOutcome = "";
        if (!InternetFirewallDriftCompare.TryParseCaptureJson(captureStdout, out var actualRules, out var actualProfiles))
        {
            failureOutcome = "apply_failed:drift_verify_parse";
            return false;
        }

        if (!InternetFirewallDriftCompare.SetsMatch(desiredRules, actualRules))
        {
            failureOutcome = "apply_failed:drift_verify_rules";
            return false;
        }

        if (!InternetFirewallOffProfileDrift.ProfilesMatchOffDesired(actualProfiles))
        {
            failureOutcome = "apply_failed:drift_verify_profiles";
            return false;
        }

        return true;
    }
}
