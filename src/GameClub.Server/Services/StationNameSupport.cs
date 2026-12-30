using System.Globalization;
using System.Text;

namespace GameClub.Server.Services;

internal static class StationNameSupport
{
    public const int AdvisoryLockKey = 884_2004;

    public static string NormalizeForUniqueness(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return string.Empty;
        }

        var trimmed = name.Trim();
        var sb = new StringBuilder(trimmed.Length);
        foreach (var ch in trimmed.Normalize(NormalizationForm.FormC))
        {
            sb.Append(ch switch
            {
                'ي' => 'ی',
                'ك' => 'ک',
                '۰' => '0',
                '۱' => '1',
                '۲' => '2',
                '۳' => '3',
                '۴' => '4',
                '۵' => '5',
                '۶' => '6',
                '۷' => '7',
                '۸' => '8',
                '۹' => '9',
                _ => ch,
            });
        }

        return sb.ToString().ToUpper(CultureInfo.InvariantCulture);
    }
}
