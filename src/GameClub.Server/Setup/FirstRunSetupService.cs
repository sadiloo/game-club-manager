using System.Net;
using GameClub.Server.Controllers;
using GameClub.Server.Data;
using GameClub.Server.Data.Entities;
using GameClub.Server.Operator;
using GameClub.Server.Services;
using Microsoft.EntityFrameworkCore;

namespace GameClub.Server.Setup;

public sealed record FirstRunSetupStatus(bool NeedsSetup, bool CanSetupHere);

public sealed record FirstRunSetupUserRequest(string? Username, string? Pin, string? PinConfirm, string? Role);

public sealed class FirstRunSetupService(
    AppDbContext db,
    AuditService audit,
    IHttpContextAccessor http)
{
    public const int AdvisoryLockKey = 884_2003;
    public const int MaxManagers = 10;
    public const int MaxOperators = 10;

    public const string LocalhostOnlyMessage =
        "راه‌اندازی اولیه فقط از خود رایانهٔ سرور قابل انجام است. پنل را روی رایانهٔ سرور باز کنید و حساب‌ها را بسازید.";

    public async Task<FirstRunSetupStatus> GetStatusAsync(CancellationToken ct)
    {
        var needsSetup = !await db.OperatorUsers.AnyAsync(ct);
        return new FirstRunSetupStatus(needsSetup, IsLoopbackRequest());
    }

    public async Task<int> CompleteAsync(IReadOnlyList<FirstRunSetupUserRequest>? users, CancellationToken ct)
    {
        if (!IsLoopbackRequest())
        {
            throw new ApiException(StatusCodes.Status403Forbidden, "setup_localhost_only", LocalhostOnlyMessage);
        }

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock({0})", AdvisoryLockKey);

        if (await db.OperatorUsers.AnyAsync(ct))
        {
            throw new ApiException(StatusCodes.Status409Conflict, "setup_already_done",
                "حساب‌ها قبلاً روی این سرور ساخته شده‌اند. با حساب خودتان وارد شوید.");
        }

        var prepared = ValidateAll(users);
        foreach (var row in prepared)
        {
            var entity = new OperatorUserEntity
            {
                Id = Guid.NewGuid(),
                Username = row.Username,
                Role = row.Role,
                IsActive = true,
            };
            entity.PinHash = OperatorAuthService.HashPin(entity, row.Pin);
            db.OperatorUsers.Add(entity);
        }

        audit.Stage("operator.first_run_setup", new
        {
            users = prepared.Select(u => new { username = u.Username, role = u.Role.ToString() }).ToArray(),
        });
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return prepared.Count;
    }

    internal bool IsLoopbackRequest()
    {
        var remote = http.HttpContext?.Connection.RemoteIpAddress;
        return LocalOpenSessionsController.IsLoopbackAddress(remote, allowAnonymousNull: false);
    }

    private static List<PreparedUser> ValidateAll(IReadOnlyList<FirstRunSetupUserRequest>? users)
    {
        if (users is null || users.Count == 0)
        {
            throw FieldError(0, "username", "username_required", "نام کاربری را وارد کنید.");
        }

        var prepared = new List<PreparedUser>(users.Count);
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var managers = 0;
        var operators = 0;

        for (var i = 0; i < users.Count; i++)
        {
            var raw = users[i];
            var username = (raw.Username ?? string.Empty).Trim();
            ValidateUsername(i, username);
            if (!seen.Add(username))
            {
                throw FieldError(i, "username", "duplicate_username_form",
                    "این نام کاربری برای حساب دیگری در همین فرم انتخاب شده است.");
            }

            var pin = NormalizeDigits(raw.Pin);
            var confirm = NormalizeDigits(raw.PinConfirm);
            ValidatePinPair(i, pin, confirm);

            if (!DatabaseSeed.TryParseRoleName(raw.Role, out var role)
                || role is not (UserRole.Manager or UserRole.Operator))
            {
                throw FieldError(i, "role", "invalid_role",
                    "نقش کاربر درست نیست. یکی از نقش‌های مالک، مدیر یا اپراتور را انتخاب کنید.");
            }

            if (role == UserRole.Manager) managers++;
            else operators++;

            prepared.Add(new PreparedUser(username, pin, role));
        }

        if (managers < 1)
        {
            throw new ApiException(StatusCodes.Status400BadRequest, "manager_required", "نام کاربری را وارد کنید.");
        }

        if (operators < 1)
        {
            throw new ApiException(StatusCodes.Status400BadRequest, "operator_required", "نام کاربری را وارد کنید.");
        }

        if (managers > MaxManagers || operators > MaxOperators)
        {
            throw new ApiException(StatusCodes.Status400BadRequest, "setup_cap", "کار انجام نشد. دوباره تلاش کنید.");
        }

        return prepared;
    }

    private static void ValidateUsername(int index, string username)
    {
        if (username.Length == 0)
        {
            throw FieldError(index, "username", "username_required", "نام کاربری را وارد کنید.");
        }

        if (username.Length < 3 || username.Length > 20)
        {
            throw FieldError(index, "username", "username_length", "نام کاربری باید ۳ تا ۲۰ نویسه باشد.");
        }

        foreach (var c in username)
        {
            var ok = (c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || c == '_' || c == '.';
            if (!ok)
            {
                throw FieldError(index, "username", "username_charset", "نام کاربری فقط حرف لاتین، رقم، _ و . می‌پذیرد.");
            }
        }
    }

    private static void ValidatePinPair(int index, string pin, string confirm)
    {
        if (pin.Length == 0)
        {
            throw FieldError(index, "pin", "pin_required", "رمز را وارد کنید.");
        }

        if (pin.Length < 4 || pin.Length > 8 || pin.Any(c => c < '0' || c > '9'))
        {
            throw FieldError(index, "pin", "pin_length", "رمز باید ۴ تا ۸ رقم باشد.");
        }

        if (IsWeakPin(pin))
        {
            throw FieldError(index, "pin", "pin_weak", "این رمز ساده است و پذیرفته نمی‌شود.");
        }

        if (confirm.Length == 0)
        {
            throw FieldError(index, "pinConfirm", "pin_confirm_required", "رمز را دوباره وارد کنید.");
        }

        if (!string.Equals(pin, confirm, StringComparison.Ordinal))
        {
            throw FieldError(index, "pinConfirm", "pin_mismatch", "دو رمز یکی نیستند.");
        }
    }

    internal static bool IsWeakPin(string pin)
    {
        if (pin is "1234" or "1111" or "0000") return true;
        if (pin.Length == 0) return false;
        return pin.All(c => c == pin[0]);
    }

    internal static string NormalizeDigits(string? value)
    {
        if (string.IsNullOrEmpty(value)) return string.Empty;
        var chars = new char[value.Length];
        var n = 0;
        foreach (var c in value)
        {
            if (c is >= '0' and <= '9') chars[n++] = c;
            else if (c is >= '\u06F0' and <= '\u06F9') chars[n++] = (char)('0' + (c - '\u06F0'));
            else if (c is >= '\u0660' and <= '\u0669') chars[n++] = (char)('0' + (c - '\u0660'));
        }

        return new string(chars, 0, n);
    }

    private static ApiException FieldError(int index, string field, string code, string message) =>
        new(StatusCodes.Status400BadRequest, code, message)
        {
            Extras = new Dictionary<string, object>
            {
                ["index"] = index,
                ["field"] = field,
            },
        };

    private sealed record PreparedUser(string Username, string Pin, UserRole Role);
}
