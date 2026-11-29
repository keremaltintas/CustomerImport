using System.Globalization;

namespace CustomerImport.Application.Import.Validation.Rules;

/// <summary>
/// CSV'de kullanılabilecek tarih formatlarını ayrıştırır.
/// </summary>
internal static class DateParsing
{
    private static readonly string[] DateFormats =
    [
        "yyyy-MM-dd", "dd.MM.yyyy", "d.M.yyyy", "dd/MM/yyyy", "d/M/yyyy", "yyyy/MM/dd", "yyyyMMdd"
    ];

    private static readonly string[] DateTimeFormats =
    [
        "yyyy-MM-dd", "yyyy-MM-dd HH:mm", "yyyy-MM-dd HH:mm:ss", "yyyy-MM-ddTHH:mm:ss", "yyyy-MM-ddTHH:mm:ss.FFFFFFF",
        "yyyy-MM-ddTHH:mm:ssZ", "yyyy-MM-ddTHH:mm:ss.FFFFFFFZ",
        "dd.MM.yyyy", "dd.MM.yyyy HH:mm", "dd.MM.yyyy HH:mm:ss", "d.M.yyyy", "d.M.yyyy HH:mm", "d.M.yyyy HH:mm:ss",
        "dd/MM/yyyy", "dd/MM/yyyy HH:mm", "dd/MM/yyyy HH:mm:ss", "yyyy/MM/dd", "yyyy/MM/dd HH:mm:ss"
    ];

    public const string SupportedFormatsText = "yyyy-MM-dd, dd.MM.yyyy, dd/MM/yyyy (saat opsiyonel: HH:mm[:ss])";

    public static bool TryParseDate(string value, out DateOnly date)
        => DateOnly.TryParseExact(value, DateFormats, CultureInfo.InvariantCulture, DateTimeStyles.AllowWhiteSpaces, out date);

    public static bool TryParseDateTime(string value, out DateTime dateTime)
    {
        if (DateTime.TryParseExact(value, DateTimeFormats, CultureInfo.InvariantCulture,
                DateTimeStyles.AllowWhiteSpaces | DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal,
                out dateTime))
        {
            dateTime = DateTime.SpecifyKind(dateTime, DateTimeKind.Utc);
            return true;
        }
        return false;
    }
}
