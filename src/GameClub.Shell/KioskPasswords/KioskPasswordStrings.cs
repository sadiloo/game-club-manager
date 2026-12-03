using System;

namespace GameClub.Shell.KioskPasswords;

/// <summary>Verbatim Persian copy from spec-mvp-shell-tray v2.7.1 (agent store pin).</summary>
public static class KioskPasswordStrings
{
    public const string WindowTitle = "چک‌پوینت — رمزهای کیوسک";
    public const string TrayMenuKioskPw = "رمزهای کیوسک…";
    public const string LoginTitle = "تأیید مدیر";
    public const string LoginBody = "برای ساختن یا عوض کردن رمزهای کیوسک، اول با حساب مدیر وارد شوید.";
    public const string LoginUsername = "نام کاربری";
    public const string LoginPassword = "رمز";
    public const string LoginSubmit = "ورود";
    public const string LoginChecking = "در حال بررسی…";
    public const string Loading = "در حال خواندن…";
    public const string ErrUsernameEmpty = "نام کاربری را وارد کنید.";
    public const string ErrPasswordEmpty = "رمز را وارد کنید.";
    public const string ErrInvalidLogin = "نام کاربری یا رمز اشتباه است.";
    public const string ErrLocked = "این حساب به‌خاطر ۵ رمز اشتباه قفل شده است. بعد از ۱۵ دقیقه خودکار باز می‌شود، یا مدیر یا مالک دیگری زودتر بازش می‌کند.";
    public const string ErrRole = "فقط مدیر یا مالک می‌تواند رمزهای کیوسک را بسازد یا عوض کند.";
    public const string ErrOffline = "سرور در دسترس نیست. اول سرور را روشن کنید.";
    public const string ErrGeneric = "کار انجام نشد. دوباره امتحان کنید.";
    public const string ErrRelogin = "دوباره وارد شوید.";
    public const string Title = "رمزهای کیوسک";
    public const string Body = "کیوسک‌ها رمز تازه را با اتصال بعدی می‌گیرند.";
    public const string SignedIn = "واردشده: ⁨{username}⁩";
    public const string ManagerTitle = "رمز مدیر کیوسک";
    public const string OperatorTitle = "رمز اپراتور کیوسک";
    public const string ManagerHint = "کیوسک‌ها در راه‌اندازی اول همین رمز را می‌پرسند. منوی مدیر کیوسک هم با همین رمز باز می‌شود.";
    public const string OperatorHint = "منوی اپراتور کیوسک با این رمز باز می‌شود.";
    public const string StateSet = "ساخته شده";
    public const string StateNotSet = "هنوز ساخته نشده";
    public const string OldPassword = "رمز فعلی";
    public const string ErrOldEmpty = "رمز فعلی را وارد کنید.";
    public const string ErrOldWrong = "رمز فعلی اشتباه است.";
    public const string NewPassword = "رمز تازه";
    public const string NewRepeat = "تکرار رمز تازه";
    public const string NewHelper = "دست‌کم ۶ نویسه؛ فقط حرف لاتین و رقم.";
    public const string BtnCreate = "ساختن رمز";
    public const string BtnChange = "عوض کردن رمز";
    public const string BtnSaving = "در حال ذخیره…";
    public const string ErrNewEmpty = "رمز تازه را وارد کنید.";
    public const string ErrRepeatEmpty = "رمز تازه را دوباره وارد کنید.";
    public const string ErrTooShort = "رمز باید دست‌کم ۶ نویسه باشد.";
    public const string ErrTooLong = "رمز نباید بیش از ۱۲۸ نویسه باشد.";
    public const string ErrCharset = "رمز فقط حرف لاتین و رقم می‌پذیرد.";
    public const string ErrMismatch = "دو رمز یکی نیستند.";
    public const string ErrMustDiffer = "رمز مدیر کیوسک و رمز اپراتور کیوسک باید فرق داشته باشند.";
    public const string Saved = "ذخیره شد. با اتصال بعدی کیوسک اعمال می‌شود.";
    public const string EyeShow = "نمایش رمز";
    public const string EyeHide = "پنهان کردن رمز";
    public const string Close = "بستن";

    public static string FormatSignedIn(string username) =>
        SignedIn.Replace("{username}", username ?? "");
}