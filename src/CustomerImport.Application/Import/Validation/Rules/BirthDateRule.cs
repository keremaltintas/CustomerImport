using CustomerImport.Application.Import.Schema;

namespace CustomerImport.Application.Import.Validation.Rules;

/// <summary>
/// Doğum tarihi geçerli bir tarih olmalı, gelecekte olmamalı ve 120 yıldan eski olmamalıdır.
/// </summary>
public sealed class BirthDateRule : RecordValidationRule
{
    public const int MaxAgeYears = 120;

    public override int Order => 60;

    public override void Validate(CustomerCsvRecord record, RecordValidationContext context)
    {
        if (context.MissingFields.Contains(CustomerCsvSchema.BirthDate)) return;

        if (!DateParsing.TryParseDate(record.BirthDate, out var birthDate))
        {
            context.AddError($"Doğum tarihi geçersiz formatta: '{record.BirthDate}'. Desteklenen formatlar: {DateParsing.SupportedFormatsText}");
            return;
        }

        if (birthDate > context.Today)
        {
            context.AddError("Doğum tarihi gelecekte bir tarih olamaz.");
            return;
        }

        if (birthDate < context.Today.AddYears(-MaxAgeYears))
        {
            context.AddError($"Doğum tarihi {MaxAgeYears} yıldan daha eski olamaz.");
            return;
        }

        context.BirthDate = birthDate;
    }
}
