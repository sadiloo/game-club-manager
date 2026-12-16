using GameClub.Billing;
using GameClub.Server.Services;

namespace GameClub.Server.Tests;

/// <summary>S51-02 catalog unit tests (no HTTP host). C1/C2 copy + M-CAT-FALLBACK.</summary>
public sealed class S51_02_BillingExceptionUserMessagesTests
{
    public const string Fallback = "کار انجام نشد. دوباره تلاش کنید.";

    [Fact]
    public void unknown_code_returns_generic_persian_fallback()
    {
        var msg = BillingExceptionUserMessages.ForCode("no_such_code_ever");
        Assert.Equal(Fallback, msg);
    }

    [Fact]
    public void null_or_empty_code_returns_generic_persian_fallback()
    {
        Assert.Equal(Fallback, BillingExceptionUserMessages.ForCode(null));
        Assert.Equal(Fallback, BillingExceptionUserMessages.ForCode(""));
    }

    [Theory]
    [MemberData(nameof(BillingCodes))]
    public void billing_code_maps_to_locked_persian(string code, string expected)
    {
        Assert.Equal(expected, BillingExceptionUserMessages.ForCode(code));
    }

    public static IEnumerable<object[]> BillingCodes()
    {
        yield return new object[] { "invalid_account", "حساب نامعتبر است." };
        yield return new object[] { "invalid_date", "تاریخ را درست وارد کنید." };
        yield return new object[] { "invalid_invoice", "صورتحساب نامعتبر است." };
        yield return new object[] { "invalid_level", "سطح یا جدول سطح‌ها درست نیست. نام‌ها، ساعت‌ها و درصدها را بررسی کنید." };
        yield return new object[] { "invalid_money", "مبلغ را درست وارد کنید." };
        yield return new object[] { "invalid_payment", "پرداخت نامعتبر است." };
        yield return new object[] { "invalid_policy", "تنظیم تولد درست نیست. درصد و نوع بازه را بررسی کنید." };
        yield return new object[] { "invalid_session", "این جلسه برای این کار آماده نیست. صفحه را تازه کنید." };
        yield return new object[] { "invalid_tariff", "تعرفه نامعتبر است." };
        yield return new object[] { "invalid_time", "زمان را درست وارد کنید." };
        yield return new object[] { "invalid_topup", "شارژ نامعتبر است." };
        yield return new object[] { "not_eligible", "امکان‌پذیر نیست." };
        yield return new object[] { "outside_window", "خارج از بازهٔ مجاز است." };
        yield return new object[] { "pc_pause", "توقف کامپیوتر نامعتبر است." };
        yield return new object[] { "tariff_not_found", "تعرفه پیدا نشد." };
    }

    [Theory]
    [MemberData(nameof(SweepCodes))]
    public void sweep_code_maps_to_locked_persian(string code, string expected)
    {
        var msg = BillingExceptionUserMessages.ForCode(code);
        Assert.Equal(expected, msg);
        Assert.Matches(@"[\u0600-\u06FF]", msg);
    }

    public static IEnumerable<object[]> SweepCodes()
    {
        yield return new object[] { "already_closed", "شیفت قبلاً بسته شده است." };
        yield return new object[] { "already_paused", "جلسه از قبل متوقف شده است." };
        yield return new object[] { "auth", "ورود اپراتور لازم است." };
        yield return new object[] { "awaiting_payment", "برای این جلسه قبلاً صورتحساب باز شده است." };
        yield return new object[] { "before_checkpoint", "زمان پایان باید از آخرین نقطهٔ کنترل پذیرفته‌شده به بعد باشد." };
        yield return new object[] { "bill_open", "صورتحساب از قبل باز است." };
        yield return new object[] { "billing_error", "کار انجام نشد. دوباره تلاش کنید." };
        yield return new object[] { "catalog_busy", "قلم فهرست قفل است." };
        yield return new object[] { "checkpoint_in_future", "زمان نقطهٔ کنترل نمی‌تواند بیشتر از ۶۰ ثانیه جلوتر از زمان سرور باشد." };
        yield return new object[] { "client_start_time", "زمان شروع جلسه را سرور تعیین می‌کند؛ startedAt نفرستید." };
        yield return new object[] { "closed", "این جلسه بسته شده است." };
        yield return new object[] { "command_id_required", "شناسهٔ دستور (commandId) الزامی است." };
        yield return new object[] { "command_id_reused", "شناسهٔ دستور قبلاً با درخواست دیگری استفاده شده است." };
        yield return new object[] { "command_required", "شناسهٔ دستور الزامی است." };
        yield return new object[] { "correction_exceeds_balance", "این اصلاح موجودی پرداختی مشتری را منفی می‌کند، چون مشتری قبلاً خرج کرده است. اصلاح انجام نشد؛ به مدیر خبر دهید." };
        yield return new object[] { "correction_window_closed", "شیفت این شارژ بسته شده است. فقط مدیر می‌تواند اصلاحش کند." };
        yield return new object[] { "description_required", "توضیح را وارد کنید." };
        yield return new object[] { "duplicate_membership_code", "کد عضویت قبلاً استفاده شده است." };
        yield return new object[] { "duplicate_mobile", "مشتری با این موبایل وجود دارد." };
        yield return new object[] { "duplicate_name", "بازی‌ای با این نام قبلاً ثبت شده است." };
        yield return new object[] { "duplicate_option", "برای یک گزینه کنسول بیش از یک نرخ ثبت شده است." };
        yield return new object[] { "duplicate_station", "ایستگاه از قبل وجود دارد." };
        yield return new object[] { "empty_sale", "دست‌کم یک قلم اضافه کنید." };
        yield return new object[] { "explanation_required", "توضیح اختلاف الزامی است." };
        yield return new object[] { "forbidden", "شما اجازهٔ این کار را ندارید." };
        yield return new object[] { "free_idle_forbidden", "فقط مدیر یا مالک می‌تواند این را عوض کند." };
        yield return new object[] { "free_idle_invalid", "یک عدد کامل از ۱ تا ۲۴۰ وارد کنید." };
        yield return new object[] { "future_end", "زمان پایان نمی‌تواند در آینده باشد." };
        yield return new object[] { "game_disabled", "بازی برای این گزینه غیرفعال است." };
        yield return new object[] { "game_required", "انتخاب بازی الزامی است." };
        yield return new object[] { "game_tariff_not_found", "برای این بازی و گزینه نرخ تعریف نشده است." };
        yield return new object[] { "gift_already_spent", "هدیهٔ این شارژ خرج شده است." };
        yield return new object[] { "gift_cap_exceeded", "هدیه از سقف مجاز اپراتور بیشتر است." };
        yield return new object[] { "gift_not_allowed_with_debt", "مشتری بدهی دارد و این شارژ بدهی را کامل صاف نمی‌کند. شارژ را بدون هدیه دوباره ثبت کنید." };
        yield return new object[] { "in_use", "این بازی در جلسه استفاده شده؛ حذف نکنید و غیرفعال کنید." };
        yield return new object[] { "inactive", "این ایستگاه غیرفعال است." };
        yield return new object[] { "insufficient_stock", "موجودی نمی‌تواند منفی شود." };
        yield return new object[] { "invalid_cap", "سقف درصد درست نیست. عددی بین ۰ و ۱۰۰ وارد کنید." };
        yield return new object[] { "invalid_catalog", "شناسه و نام کالا الزامی است." };
        yield return new object[] { "invalid_client_ip", "کار انجام نشد. دوباره تلاش کنید." };
        yield return new object[] { "invalid_float", "تنخواه نمی‌تواند منفی باشد." };
        yield return new object[] { "invalid_floor", "مقدار واردشده برای سقف بدهی پذیرفته نشد. مقدار را بررسی کنید." };
        yield return new object[] { "invalid_gift", "هدیه نمی‌تواند منفی باشد." };
        yield return new object[] { "invalid_ip_lock_settings", "کار انجام نشد. دوباره تلاش کنید." };
        yield return new object[] { "invalid_level", "سطح یا جدول سطح‌ها درست نیست. نام‌ها، ساعت‌ها و درصدها را بررسی کنید." };
        yield return new object[] { "invalid_method", "روش شارژ را درست انتخاب کنید." };
        yield return new object[] { "invalid_mobile", "شماره موبایل الزامی است." };
        yield return new object[] { "invalid_mode", "حالت بازی نامعتبر است." };
        yield return new object[] { "invalid_money", "مبلغ را درست وارد کنید." };
        yield return new object[] { "invalid_month", "ماه نامعتبر است" };
        yield return new object[] { "invalid_name", "نام بازی الزامی است." };
        yield return new object[] { "invalid_opening", "ماندهٔ افتتاحیه درست نیست. مبلغ، ساعت بازی و سطح را بررسی کنید." };
        yield return new object[] { "invalid_option", "برای حالت آفلاین باید تعداد بازیکن مشخص شود." };
        yield return new object[] { "invalid_players", "تعداد بازیکن باید بین ۱ تا ۴ باشد." };
        yield return new object[] { "invalid_rate", "نرخ شبانه بازی باید خالی یا بیشتر از صفر باشد." };
        yield return new object[] { "invalid_rounding", "گام گرد کردن باید بیشتر از صفر باشد." };
        yield return new object[] { "invalid_session", "این جلسه برای این کار آماده نیست. صفحه را تازه کنید." };
        yield return new object[] { "invalid_state", "وضعیت این جلسه برای این کار مناسب نیست. صفحه را تازه کنید." };
        yield return new object[] { "invalid_station", "شناسهٔ ایستگاه الزامی است." };
        yield return new object[] { "invalid_user", "نام کاربری و پین الزامی است." };
        yield return new object[] { "manual_settle", "جلسه در انتظار تسویهٔ دستی است." };
        yield return new object[] { "no_bill", "صورتحساب بازی برای لغو نیست." };
        yield return new object[] { "no_change", "مقدار تازه با مقدار فعلی فرقی ندارد." };
        yield return new object[] { "no_group", "برای این ایستگاه گروهی تعیین نشده است." };
        yield return new object[] { "no_open_shift", "شیفتی باز نیست. اول شیفت را باز کنید." };
        yield return new object[] { "no_sale", "فروش بازی برای جلسه نیست." };
        yield return new object[] { "not_buffet_only", "این فروش بوفهٔ مستقل نیست." };
        yield return new object[] { "not_console", "این کار برای این نوع ایستگاه مجاز نیست." };
        yield return new object[] { "not_found", "این مورد پیدا نشد. صفحه را تازه کنید." };
        yield return new object[] { "not_manual_settle", "جلسه در انتظار تسویهٔ دستی نیست." };
        yield return new object[] { "not_paused", "جلسه متوقف نیست." };
        yield return new object[] { "not_pc", "تغییر اینترنت فقط برای PC مجاز است." };
        yield return new object[] { "not_pc_group", "فقط گروه‌های PC مجاز هستند." };
        yield return new object[] { "not_pending", "این مورد قبلاً انجام شده است. صفحه را تازه کنید." };
        yield return new object[] { "not_stocked", "فقط اقلام انباری موجودی دارند." };
        yield return new object[] { "not_transferable", "جلسه در این وضعیت قابل انتقال نیست." };
        yield return new object[] { "offline_pair_required", "نرخ آفلاین روز و شب را با هم وارد کنید." };
        yield return new object[] { "offline_rate_missing", "نرخ آفلاین این گروه وارد نشده است." };
        yield return new object[] { "opening_exists", "ماندهٔ افتتاحیهٔ این عضو قبلاً ثبت شده است." };
        yield return new object[] { "pc_pause", "توقف کامپیوتر نامعتبر است." };
        yield return new object[] { "reason_required", "دلیل ابطال را وارد کنید." };
        yield return new object[] { "revert_missing", "وضعیت بازگشت صورتحساب موجود نیست." };
        yield return new object[] { "sale_busy", "فروش در حال به‌روزرسانی است." };
        yield return new object[] { "same_station", "نمی‌توان جلسه را به همان ایستگاه منتقل کرد." };
        yield return new object[] { "self_unlock_forbidden", "کار انجام نشد. دوباره تلاش کنید." };
        yield return new object[] { "session_busy", "جلسه در حال به‌روزرسانی است. چند لحظه بعد دوباره تلاش کنید." };
        yield return new object[] { "session_disposition_required", "قبل از بستن برای هر جلسهٔ باز باید تسویه یا انتقال انتخاب شود." };
        yield return new object[] { "session_elsewhere", "عضو جلسهٔ بازی PC باز دارد." };
        yield return new object[] { "shift_busy", "شیفت در حال به‌روزرسانی است." };
        yield return new object[] { "shift_closed", "این شیفت بسته شده است." };
        yield return new object[] { "shift_open", "یک شیفت از قبل باز است." };
        yield return new object[] { "shifts_disabled", "شیفت در تنظیمات خاموش است." };
        yield return new object[] { "stale_bill", "این مورد جای دیگری تغییر کرده است. صفحه را تازه کنید و دوباره تلاش کنید." };
        yield return new object[] { "stale_version", "جلسه جای دیگری تغییر کرده است. صفحه را تازه کنید و دوباره تلاش کنید." };
        yield return new object[] { "station_busy", "این ایستگاه الان نمی‌تواند جلسه بگیرد." };
        yield return new object[] { "target_required", "ایستگاه مقصد الزامی است." };
        yield return new object[] { "target_unavailable", "این ایستگاه جلسهٔ جدید نمی‌پذیرد." };
        yield return new object[] { "tariff_not_found", "تعرفه پیدا نشد." };
        yield return new object[] { "test_mode", "ایستگاه در حالت آزمایش است." };
        yield return new object[] { "transfer_type", "جلسهٔ کنسول و کامپیوتر به هم منتقل نمی‌شوند." };
        yield return new object[] { "unauthorized", "ورود اپراتور لازم است." };
        yield return new object[] { "unknown_category", "دسته یافت نشد." };
        yield return new object[] { "unknown_console_option", "این گزینه در نرخ ایستگاه کنسول تعریف نشده است." };
        yield return new object[] { "unknown_group", "گروه ناشناخته است." };
        yield return new object[] { "unknown_method", "روش پرداخت ناشناخته است." };
        yield return new object[] { "unknown_rate_line", "خط نرخی برای این گروه و گزینه نیست." };
        yield return new object[] { "version_required", "نسخهٔ جلسه (expectedVersion) الزامی است." };
    }
}
