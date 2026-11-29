using CustomerImport.Application.Common;
using CustomerImport.Domain.Entities;
using CustomerImport.Domain.Enums;

namespace CustomerImport.Application.Dtos;

/// <summary>Dosya yükleme isteği (web katmanından bağımsız).</summary>
public sealed record FileUploadRequest(string FileName, long Length, string? ContentType, Func<Stream> OpenReadStream);

/// <summary>Dosya yükleme sonucu.</summary>
/// <param name="ImportJobId">İşlem kimliği.</param>
/// <param name="TransactionNumber">Benzersiz işlem numarası.</param>
/// <param name="FileName">Yüklenen dosyanın adı.</param>
/// <param name="Status">İşlem durumu (yükleme sonrası her zaman Pending).</param>
/// <param name="Message">Kullanıcıya bilgi mesajı.</param>
public sealed record UploadResultDto(Guid ImportJobId, string TransactionNumber, string FileName, ImportStatus Status, string Message);

/// <summary>Aktarım işleminin durumu ve sayaçları.</summary>
public sealed record ImportJobDto(
    Guid Id,
    string TransactionNumber,
    string FileName,
    long FileSizeBytes,
    DateTime UploadedAt,
    ImportStatus Status,
    long TotalRecords,
    long ProcessedRecords,
    long SuccessfulRecords,
    long FailedRecords,
    long DuplicateRecords,
    DateTime? StartedAt,
    DateTime? CompletedAt,
    double? DurationSeconds,
    string? FailureReason)
{
    public static ImportJobDto From(ImportJob job) => new(
        job.Id,
        job.TransactionNumber,
        job.FileName,
        job.FileSizeBytes,
        job.UploadedAt,
        job.Status,
        job.TotalRecords,
        job.ProcessedRecords,
        job.SuccessfulRecords,
        job.FailedRecords,
        job.DuplicateRecords,
        job.StartedAt,
        job.CompletedAt,
        job.Duration is { } d ? Math.Round(d.TotalSeconds, 2) : null,
        job.FailureReason);
}

/// <summary>İşlem sonucunun özeti.</summary>
public sealed record ImportSummaryDto(
    Guid ImportJobId,
    string TransactionNumber,
    string FileName,
    ImportStatus Status,
    DateTime UploadedAt,
    DateTime? StartedAt,
    DateTime? CompletedAt,
    double? DurationSeconds,
    long TotalRecords,
    long ProcessedRecords,
    long SuccessfulRecords,
    long FailedRecords,
    long DuplicateRecords,
    double SuccessRate,
    double FailureRate,
    double DuplicateRate,
    double? RecordsPerSecond,
    IReadOnlyDictionary<string, long> ErrorsByType,
    string Summary);

/// <summary>Hatalı kayıt.</summary>
public sealed record ImportErrorDto(
    long RowNumber,
    ImportErrorType ErrorType,
    string ErrorMessage,
    string? CustomerNumber,
    string? NationalId,
    string? RawData)
{
    public static ImportErrorDto From(ImportError e)
        => new(e.RowNumber, e.ErrorType, e.ErrorMessage, e.CustomerNumber, e.NationalId, e.RawData);
}

/// <summary>Aktarım geçmişi filtreleri.</summary>
public sealed record ImportJobQuery : PageRequest
{
    /// <summary>Duruma göre filtre.</summary>
    public ImportStatus? Status { get; init; }

    /// <summary>Dosya adında arama.</summary>
    public string? FileName { get; init; }

    /// <summary>Bu tarihten (UTC) sonra yüklenenler.</summary>
    public DateTime? UploadedFrom { get; init; }

    /// <summary>Bu tarihten (UTC) önce yüklenenler.</summary>
    public DateTime? UploadedTo { get; init; }
}

/// <summary>Hatalı kayıt filtreleri.</summary>
public sealed record ImportErrorQuery : PageRequest
{
    /// <summary>Hata türüne göre filtre (Format, Validation, Duplicate).</summary>
    public ImportErrorType? ErrorType { get; init; }
}

/// <summary>Hata raporu dışa aktarımı.</summary>
public sealed record ErrorReportExport(string FileName, Func<Stream, CancellationToken, Task> WriteToAsync);
