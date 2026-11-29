using CustomerImport.Domain.Common;
using CustomerImport.Domain.Enums;

namespace CustomerImport.Domain.Entities;

/// <summary>
/// Yüklenen bir CSV dosyasının aktarım işlemini temsil eder.
/// Durum geçişleri yalnızca bu sınıfın metotları üzerinden yapılabilir:
/// Pending → Processing → (Completed | PartiallyCompleted | Failed)
/// </summary>
public sealed class ImportJob : BaseEntity
{
    public const int MaxFailureReasonLength = 2000;

    private ImportJob() { } // EF Core için

    public string TransactionNumber { get; private set; } = default!;
    public string FileName { get; private set; } = default!;
    public string StoredFilePath { get; private set; } = default!;
    public long FileSizeBytes { get; private set; }
    public DateTime UploadedAt { get; private set; }

    public ImportStatus Status { get; private set; }

    public long TotalRecords { get; private set; }
    public long ProcessedRecords { get; private set; }
    public long SuccessfulRecords { get; private set; }
    public long FailedRecords { get; private set; }
    public long DuplicateRecords { get; private set; }

    public DateTime? StartedAt { get; private set; }
    public DateTime? CompletedAt { get; private set; }
    public string? FailureReason { get; private set; }

    /// <summary>İşlemin sürdüğü toplam süre (veritabanında tutulmaz).</summary>
    public TimeSpan? Duration => StartedAt is null ? null : (CompletedAt ?? DateTime.UtcNow) - StartedAt.Value;

    public bool IsFinished => Status is ImportStatus.Completed or ImportStatus.PartiallyCompleted or ImportStatus.Failed;

    public static ImportJob Create(string fileName, string storedFilePath, long fileSizeBytes, DateTime utcNow)
    {
        if (string.IsNullOrWhiteSpace(fileName))
            throw new DomainException("Dosya adı boş olamaz.");
        if (string.IsNullOrWhiteSpace(storedFilePath))
            throw new DomainException("Dosyanın saklandığı yol boş olamaz.");
        if (fileSizeBytes <= 0)
            throw new DomainException("Dosya boyutu sıfırdan büyük olmalıdır.");

        return new ImportJob
        {
            TransactionNumber = ValueObjects.TransactionNumber.Generate(utcNow),
            FileName = fileName,
            StoredFilePath = storedFilePath,
            FileSizeBytes = fileSizeBytes,
            UploadedAt = utcNow,
            Status = ImportStatus.Pending
        };
    }

    /// <summary>İşlemi başlatır. Yalnızca bekleyen (Pending) işler başlatılabilir.</summary>
    public void Start(DateTime utcNow)
    {
        if (Status != ImportStatus.Pending)
            throw new DomainException($"Yalnızca '{ImportStatus.Pending}' durumundaki işlemler başlatılabilir. Mevcut durum: {Status}");

        Status = ImportStatus.Processing;
        StartedAt = utcNow;
        CompletedAt = null;
        FailureReason = null;
        TotalRecords = ProcessedRecords = SuccessfulRecords = FailedRecords = DuplicateRecords = 0;
    }

    /// <summary>İşlem sırasında sayaçları günceller.</summary>
    public void UpdateProgress(long totalRead, long successful, long failed, long duplicate)
    {
        if (Status != ImportStatus.Processing)
            throw new DomainException("İlerleme yalnızca işlenmekte olan işlemler için güncellenebilir.");
        if (totalRead < 0 || successful < 0 || failed < 0 || duplicate < 0)
            throw new DomainException("Sayaçlar negatif olamaz.");

        TotalRecords = totalRead;
        SuccessfulRecords = successful;
        FailedRecords = failed;
        DuplicateRecords = duplicate;
        ProcessedRecords = successful + failed + duplicate;
    }

    /// <summary>
    /// İşlemi sonlandırır ve sonuca göre nihai durumu belirler:
    /// <list type="bullet">
    /// <item>Hiç kayıt yoksa veya hiçbir kayıt aktarılamadıysa → Failed</item>
    /// <item>Tüm kayıtlar aktarıldıysa → Completed</item>
    /// <item>Bir kısmı aktarıldıysa → PartiallyCompleted</item>
    /// </list>
    /// </summary>
    public void Complete(DateTime utcNow)
    {
        if (Status != ImportStatus.Processing)
            throw new DomainException("Yalnızca işlenmekte olan işlemler tamamlanabilir.");

        CompletedAt = utcNow;

        if (TotalRecords == 0)
        {
            Status = ImportStatus.Failed;
            FailureReason = "Dosyada işlenecek kayıt bulunamadı.";
        }
        else if (SuccessfulRecords == 0)
        {
            Status = ImportStatus.Failed;
            FailureReason = "Dosyadaki kayıtların hiçbiri aktarılamadı. Ayrıntılar için hata raporunu inceleyiniz.";
        }
        else if (FailedRecords == 0 && DuplicateRecords == 0)
        {
            Status = ImportStatus.Completed;
        }
        else
        {
            Status = ImportStatus.PartiallyCompleted;
        }
    }

    /// <summary>İşlemi hata nedeniyle başarısız olarak işaretler.</summary>
    public void Fail(string reason, DateTime utcNow)
    {
        if (IsFinished)
            throw new DomainException("Sonlanmış bir işlem tekrar başarısız olarak işaretlenemez.");

        Status = ImportStatus.Failed;
        CompletedAt = utcNow;
        StartedAt ??= utcNow;
        FailureReason = string.IsNullOrWhiteSpace(reason)
            ? "Bilinmeyen hata."
            : reason.Length > MaxFailureReasonLength ? reason[..MaxFailureReasonLength] : reason;
    }
}
