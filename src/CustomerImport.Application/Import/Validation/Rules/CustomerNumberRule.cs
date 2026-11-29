using CustomerImport.Application.Import.Schema;

namespace CustomerImport.Application.Import.Validation.Rules;

/// <summary>
/// Müşteri numarası en fazla 50 karakter olmalı; harf, rakam, tire ve alt çizgi içerebilir.
/// </summary>
public sealed class CustomerNumberRule : RecordValidationRule
{
    public const int MaxLength = 50;

    public override int Order => 10;

    public override void Validate(CustomerCsvRecord record, RecordValidationContext context)
    {
        if (context.MissingFields.Contains(CustomerCsvSchema.CustomerId)) return;

        var value = record.CustomerId;
        if (value.Length > MaxLength)
        {
            context.AddError($"Müşteri numarası en fazla {MaxLength} karakter olabilir.");
            return;
        }

        foreach (var c in value)
        {
            if (!char.IsAsciiLetterOrDigit(c) && c is not '-' and not '_')
            {
                context.AddError($"Müşteri numarası geçersiz karakter içeriyor: '{c}'. Yalnızca harf, rakam, '-' ve '_' kullanılabilir.");
                return;
            }
        }
    }
}
