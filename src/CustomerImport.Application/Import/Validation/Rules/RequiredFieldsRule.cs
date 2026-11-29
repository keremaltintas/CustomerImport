using CustomerImport.Application.Import.Schema;

namespace CustomerImport.Application.Import.Validation.Rules;

/// <summary>
/// Zorunlu alan kontrolü. Telefon dışındaki tüm alanlar zorunludur.
/// </summary>
public sealed class RequiredFieldsRule : RecordValidationRule
{
    public override int Order => 0;

    public override void Validate(CustomerCsvRecord record, RecordValidationContext context)
    {
        Check(record.CustomerId, CustomerCsvSchema.CustomerId, "Müşteri numarası", context);
        Check(record.FirstName, CustomerCsvSchema.FirstName, "Ad", context);
        Check(record.LastName, CustomerCsvSchema.LastName, "Soyad", context);
        Check(record.NationalId, CustomerCsvSchema.NationalId, "T.C. kimlik numarası", context);
        Check(record.Email, CustomerCsvSchema.Email, "E-posta", context);
        Check(record.BirthDate, CustomerCsvSchema.BirthDate, "Doğum tarihi", context);
        Check(record.CreatedDate, CustomerCsvSchema.CreatedDate, "Kayıt tarihi", context);
    }

    private static void Check(string value, string column, string displayName, RecordValidationContext context)
    {
        if (!string.IsNullOrWhiteSpace(value)) return;

        context.MissingFields.Add(column);
        context.AddError($"{displayName} ({column}) alanı zorunludur.");
    }
}
