using CustomerImport.Application.Import.Schema;

namespace CustomerImport.Application.Import.Validation.Rules;

/// <summary>
/// Ad ve soyad 2-100 karakter olmalı; harf (Türkçe karakterler dahil), boşluk, kesme işareti, nokta ve tire içerebilir.
/// </summary>
public sealed class NameRule : RecordValidationRule
{
    public const int MinLength = 2;
    public const int MaxLength = 100;

    public override int Order => 20;

    public override void Validate(CustomerCsvRecord record, RecordValidationContext context)
    {
        Check(record.FirstName, CustomerCsvSchema.FirstName, "Ad", context);
        Check(record.LastName, CustomerCsvSchema.LastName, "Soyad", context);
    }

    private static void Check(string value, string column, string displayName, RecordValidationContext context)
    {
        if (context.MissingFields.Contains(column)) return;

        if (value.Length is < MinLength or > MaxLength)
        {
            context.AddError($"{displayName} {MinLength}-{MaxLength} karakter arasında olmalıdır.");
            return;
        }

        foreach (var c in value)
        {
            if (!char.IsLetter(c) && c is not ' ' and not '\'' and not '.' and not '-')
            {
                context.AddError($"{displayName} geçersiz karakter içeriyor: '{c}'.");
                return;
            }
        }
    }
}
