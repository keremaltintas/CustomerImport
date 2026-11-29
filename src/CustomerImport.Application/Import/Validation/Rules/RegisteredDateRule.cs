using CustomerImport.Application.Import.Schema;

namespace CustomerImport.Application.Import.Validation.Rules;

/// <summary>
/// Kayıt tarihi (Created Date) geçerli olmalı, gelecekte olmamalı ve doğum tarihinden önce olmamalıdır.
/// </summary>
public sealed class RegisteredDateRule : RecordValidationRule
{
    /// <summary>Saat dilimi farklarını tolere etmek için izin verilen ileri tarih payı.</summary>
    private static readonly TimeSpan FutureTolerance = TimeSpan.FromDays(1);

    public override int Order => 70; // Doğum tarihi kuralından sonra çalışmalı

    public override void Validate(CustomerCsvRecord record, RecordValidationContext context)
    {
        if (context.MissingFields.Contains(CustomerCsvSchema.CreatedDate)) return;

        if (!DateParsing.TryParseDateTime(record.CreatedDate, out var registeredAt))
        {
            context.AddError($"Kayıt tarihi geçersiz formatta: '{record.CreatedDate}'. Desteklenen formatlar: {DateParsing.SupportedFormatsText}");
            return;
        }

        if (registeredAt > context.UtcNow + FutureTolerance)
        {
            context.AddError("Kayıt tarihi gelecekte bir tarih olamaz.");
            return;
        }

        if (context.BirthDate is { } birthDate && DateOnly.FromDateTime(registeredAt) < birthDate)
        {
            context.AddError("Kayıt tarihi doğum tarihinden önce olamaz.");
            return;
        }

        context.RegisteredAt = registeredAt;
    }
}
