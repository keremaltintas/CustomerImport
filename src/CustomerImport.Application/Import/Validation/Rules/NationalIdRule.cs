using CustomerImport.Application.Import.Schema;
using CustomerImport.Domain.Rules;

namespace CustomerImport.Application.Import.Validation.Rules;

/// <summary>
/// T.C. kimlik numarası format ve algoritma kontrolü.
/// </summary>
public sealed class NationalIdRule : RecordValidationRule
{
    public override int Order => 30;

    public override void Validate(CustomerCsvRecord record, RecordValidationContext context)
    {
        if (context.MissingFields.Contains(CustomerCsvSchema.NationalId)) return;

        var message = TurkishNationalId.Check(record.NationalId) switch
        {
            NationalIdCheckResult.Valid => null,
            NationalIdCheckResult.InvalidLength => $"T.C. kimlik numarası 11 haneli olmalıdır (bulunan: {record.NationalId.Length} hane).",
            NationalIdCheckResult.NotNumeric => "T.C. kimlik numarası yalnızca rakamlardan oluşmalıdır.",
            NationalIdCheckResult.StartsWithZero => "T.C. kimlik numarası 0 ile başlayamaz.",
            NationalIdCheckResult.InvalidChecksum => "T.C. kimlik numarası geçersiz (kontrol haneleri hatalı).",
            _ => "T.C. kimlik numarası geçersiz."
        };

        if (message is not null)
            context.AddError(message);
    }
}
