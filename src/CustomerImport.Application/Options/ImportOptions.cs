namespace CustomerImport.Application.Options;

/// <summary>
/// Dosya aktarımı ayarları (appsettings.json → "Import").
/// </summary>
public sealed class ImportOptions
{
    public const string SectionName = "Import";

    /// <summary>İzin verilen en büyük dosya boyutu (bayt). Varsayılan 300 MB (≈1 milyon satır için yeterli).</summary>
    public long MaxFileSizeBytes { get; set; } = 300L * 1024 * 1024;

    /// <summary>Bir dosyada işlenecek en fazla veri satırı.</summary>
    public int MaxRowCount { get; set; } = 1_000_000;

    /// <summary>Veritabanına toplu yazımda kullanılacak parti (batch) büyüklüğü.</summary>
    public int BatchSize { get; set; } = 5_000;

    /// <summary>İzin verilen dosya uzantıları.</summary>
    public string[] AllowedExtensions { get; set; } = [".csv"];

    /// <summary>İzin verilen içerik türleri (tarayıcılar CSV için farklı türler gönderebilir).</summary>
    public string[] AllowedContentTypes { get; set; } =
    [
        "text/csv",
        "application/csv",
        "text/plain",
        "application/vnd.ms-excel",
        "application/octet-stream"
    ];
}
