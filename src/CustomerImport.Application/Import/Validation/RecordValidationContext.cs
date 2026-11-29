namespace CustomerImport.Application.Import.Validation;

/// <summary>
/// Bir kaydın doğrulanması sırasında kurallar arasında paylaşılan durum.
/// Kurallar hata ekler ve ayrıştırdıkları (parse) değerleri burada saklar.
/// </summary>
public sealed class RecordValidationContext(DateTime utcNow)
{
    private readonly List<string> _errors = [];

    public DateTime UtcNow { get; } = utcNow;
    public DateOnly Today => DateOnly.FromDateTime(UtcNow);

    public IReadOnlyList<string> Errors => _errors;
    public bool HasErrors => _errors.Count > 0;

    /// <summary>Alanın daha önce zorunlu alan kuralından hata alıp almadığı (tekrar hata üretmemek için).</summary>
    public HashSet<string> MissingFields { get; } = new(StringComparer.Ordinal);

    public DateOnly? BirthDate { get; set; }
    public DateTime? RegisteredAt { get; set; }
    public string? NormalizedEmail { get; set; }
    public string? NormalizedPhone { get; set; }

    public void AddError(string message) => _errors.Add(message);
}
