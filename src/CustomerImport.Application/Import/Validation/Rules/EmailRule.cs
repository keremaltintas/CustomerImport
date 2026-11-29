using System.Text.RegularExpressions;
using CustomerImport.Application.Import.Schema;

namespace CustomerImport.Application.Import.Validation.Rules;

/// <summary>
/// E-posta format kontrolü. Geçerli adresler küçük harfe çevrilerek saklanır.
/// </summary>
public sealed partial class EmailRule : RecordValidationRule
{
    public const int MaxLength = 254;

    public override int Order => 40;

    public override void Validate(CustomerCsvRecord record, RecordValidationContext context)
    {
        if (context.MissingFields.Contains(CustomerCsvSchema.Email)) return;

        var email = record.Email;
        if (email.Length > MaxLength)
        {
            context.AddError($"E-posta adresi en fazla {MaxLength} karakter olabilir.");
            return;
        }

        if (!EmailRegex().IsMatch(email) || email.Contains("..", StringComparison.Ordinal))
        {
            context.AddError($"E-posta adresi geçersiz formatta: '{email}'.");
            return;
        }

        context.NormalizedEmail = email.ToLowerInvariant();
    }

    // Yerel kısım: harf, rakam ve . _ % + - ; alan adı: en az bir nokta ve 2+ harfli uzantı.
    [GeneratedRegex(@"^[A-Za-z0-9._%+\-]+@[A-Za-z0-9](?:[A-Za-z0-9\-]*[A-Za-z0-9])?(?:\.[A-Za-z0-9](?:[A-Za-z0-9\-]*[A-Za-z0-9])?)*\.[A-Za-z]{2,}$",
        RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 200)]
    private static partial Regex EmailRegex();
}
