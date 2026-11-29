namespace CustomerImport.Domain.ValueObjects;

/// <summary>
/// Her yüklenen dosya için insan tarafından okunabilir, benzersiz işlem numarası üretir.
/// Örnek: <c>IMP-20261129-124501-3F9A1C2B</c>
/// </summary>
public static class TransactionNumber
{
    public const string Prefix = "IMP";

    public static string Generate(DateTime utcNow)
    {
        var random = Guid.NewGuid().ToString("N")[..8].ToUpperInvariant();
        return $"{Prefix}-{utcNow:yyyyMMdd}-{utcNow:HHmmss}-{random}";
    }
}
