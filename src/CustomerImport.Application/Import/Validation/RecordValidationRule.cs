using CustomerImport.Application.Import.Schema;

namespace CustomerImport.Application.Import.Validation;

/// <summary>
/// Tek bir kayıt üzerinde çalışan validasyon kuralı.
/// Yeni bir kural eklemek için bu sınıftan türetip DI'a kaydetmek yeterlidir (Open/Closed prensibi).
/// </summary>
public abstract class RecordValidationRule
{
    /// <summary>Kuralların çalışma sırası. Küçük değer önce çalışır.</summary>
    public virtual int Order => 100;

    public abstract void Validate(CustomerCsvRecord record, RecordValidationContext context);
}
