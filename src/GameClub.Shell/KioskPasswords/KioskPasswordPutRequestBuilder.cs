using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace GameClub.Shell.KioskPasswords;

public static class KioskPasswordPutRequestBuilder
{
    public static PutBody Build(
        KioskPasswordSectionRole role,
        KioskPasswordCallerRole callerRole,
        bool roleSet,
        string? oldPassword,
        string newPassword)
    {
        var includeOld = ShouldSendOldPassword(callerRole, roleSet);
        return new PutBody
        {
            NewPassword = newPassword,
            OldPassword = includeOld ? oldPassword : null,
            OmitOldProperty = !includeOld,
        };
    }

    public static bool ShouldSendOldPassword(KioskPasswordCallerRole callerRole, bool roleSet)
        => callerRole == KioskPasswordCallerRole.Manager && roleSet;

    public sealed class PutBody
    {
        [JsonPropertyName("newPassword")]
        public string NewPassword { get; init; } = "";

        [JsonPropertyName("oldPassword")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? OldPassword { get; init; }

        [JsonIgnore]
        public bool OmitOldProperty { get; init; }

        public Dictionary<string, object?> ToDictionary()
        {
            var dict = new Dictionary<string, object?> { ["newPassword"] = NewPassword };
            if (!OmitOldProperty && OldPassword is not null)
            {
                dict["oldPassword"] = OldPassword;
            }

            return dict;
        }
    }
}