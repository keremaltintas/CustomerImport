using CustomerImport.Application.Import.Schema;

namespace CustomerImport.Application.Import.Validation.Rules;

/// <summary>
/// Telefon numarası (opsiyonel) kontrolü. Türkiye formatındaki numaralar kabul edilir ve
/// <c>+90XXXXXXXXXX</c> biçimine normalize edilir.
/// Kabul edilen örnekler: 5321234567, 05321234567, 905321234567, +90 532 123 45 67, (0212) 123 45 67
/// </summary>
public sealed class PhoneRule : RecordValidationRule
{
    public override int Order => 50;

    public override void Validate(CustomerCsvRecord record, RecordValidationContext context)
    {
        if (string.IsNullOrWhiteSpace(record.Phone)) return;

        if (TryNormalize(record.Phone, out var normalized))
            context.NormalizedPhone = normalized;
        else
            context.AddError($"Telefon numarası geçersiz: '{record.Phone}'. Örnek format: 05XX XXX XX XX");
    }

    public static bool TryNormalize(string input, out string? normalized)
    {
        normalized = null;
        Span<char> digits = stackalloc char[16];
        var count = 0;

        foreach (var c in input)
        {
            if (char.IsAsciiDigit(c))
            {
                if (count == digits.Length) return false;
                digits[count++] = c;
            }
            else if (c is not (' ' or '-' or '(' or ')' or '+' or '.'))
            {
                return false;
            }
        }

        ReadOnlySpan<char> national = digits[..count];
        if (national.Length == 12 && national[0] == '9' && national[1] == '0') national = national[2..];
        else if (national.Length == 11 && national[0] == '0') national = national[1..];

        // Türkiye'de alan kodları 2, 3, 4 (sabit hat) ve 5 (mobil) ile başlar.
        if (national.Length != 10 || national[0] is < '2' or > '5')
            return false;

        normalized = "+90" + national.ToString();
        return true;
    }
}
