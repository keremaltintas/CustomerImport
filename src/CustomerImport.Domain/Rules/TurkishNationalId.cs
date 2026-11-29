namespace CustomerImport.Domain.Rules;

/// <summary>
/// T.C. kimlik numarası doğrulama kuralları.
/// <list type="bullet">
/// <item>11 haneli ve yalnızca rakamlardan oluşmalıdır.</item>
/// <item>İlk hane 0 olamaz.</item>
/// <item>10. hane = ((1,3,5,7,9. hanelerin toplamı * 7) - (2,4,6,8. hanelerin toplamı)) mod 10</item>
/// <item>11. hane = (ilk 10 hanenin toplamı) mod 10</item>
/// </list>
/// </summary>
public static class TurkishNationalId
{
    public const int Length = 11;

    public static NationalIdCheckResult Check(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return NationalIdCheckResult.Empty;

        if (value.Length != Length)
            return NationalIdCheckResult.InvalidLength;

        Span<int> d = stackalloc int[Length];
        for (var i = 0; i < Length; i++)
        {
            var c = value[i];
            if (c is < '0' or > '9')
                return NationalIdCheckResult.NotNumeric;
            d[i] = c - '0';
        }

        if (d[0] == 0)
            return NationalIdCheckResult.StartsWithZero;

        var oddSum = d[0] + d[2] + d[4] + d[6] + d[8];
        var evenSum = d[1] + d[3] + d[5] + d[7];
        var tenth = ((oddSum * 7 - evenSum) % 10 + 10) % 10;
        if (tenth != d[9])
            return NationalIdCheckResult.InvalidChecksum;

        var firstTenSum = 0;
        for (var i = 0; i < 10; i++)
            firstTenSum += d[i];

        return firstTenSum % 10 == d[10]
            ? NationalIdCheckResult.Valid
            : NationalIdCheckResult.InvalidChecksum;
    }

    public static bool IsValid(string? value) => Check(value) == NationalIdCheckResult.Valid;
}

public enum NationalIdCheckResult
{
    Valid,
    Empty,
    InvalidLength,
    NotNumeric,
    StartsWithZero,
    InvalidChecksum
}
