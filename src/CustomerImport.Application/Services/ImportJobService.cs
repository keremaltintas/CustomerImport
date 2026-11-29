using CustomerImport.Application.Abstractions.Csv;
using CustomerImport.Application.Abstractions.Persistence;
using CustomerImport.Application.Abstractions.Queue;
using CustomerImport.Application.Abstractions.Reporting;
using CustomerImport.Application.Abstractions.Storage;
using CustomerImport.Application.Common;
using CustomerImport.Application.Common.Exceptions;
using CustomerImport.Application.Dtos;
using CustomerImport.Application.Import.Schema;
using CustomerImport.Application.Import.Upload;
using CustomerImport.Domain.Entities;
using CustomerImport.Domain.Enums;
using Microsoft.Extensions.Logging;

namespace CustomerImport.Application.Services;

public interface IImportJobService
{
    Task<UploadResultDto> UploadAsync(FileUploadRequest request, CancellationToken cancellationToken);
    Task<ImportJobDto> GetByIdAsync(Guid id, CancellationToken cancellationToken);
    Task<ImportJobDto> GetByTransactionNumberAsync(string transactionNumber, CancellationToken cancellationToken);
    Task<PagedResult<ImportJobDto>> ListAsync(ImportJobQuery query, CancellationToken cancellationToken);
    Task<ImportSummaryDto> GetSummaryAsync(Guid id, CancellationToken cancellationToken);
    Task<PagedResult<ImportErrorDto>> GetErrorsAsync(Guid id, ImportErrorQuery query, CancellationToken cancellationToken);
    Task<ErrorReportExport> CreateErrorReportAsync(Guid id, CancellationToken cancellationToken);
}

public sealed class ImportJobService(
    IImportJobRepository jobs,
    IImportErrorRepository errors,
    IFileStorage storage,
    IImportQueue queue,
    ICsvReader csvReader,
    IErrorReportWriter reportWriter,
    UploadedFileValidator fileValidator,
    TimeProvider time,
    ILogger<ImportJobService> logger) : IImportJobService
{
    /// <summary>
    /// Dosyayı doğrular, saklar, işlem kaydı oluşturur ve arka planda işlenmek üzere kuyruğa alır.
    /// Kayıtların işlenmesini beklemez; anında döner.
    /// </summary>
    public async Task<UploadResultDto> UploadAsync(FileUploadRequest request, CancellationToken cancellationToken)
    {
        fileValidator.Validate(request);

        string storedPath;
        await using (var content = request.OpenReadStream())
        {
            storedPath = await storage.SaveAsync(content, request.FileName, cancellationToken);
        }

        ImportJob job;
        try
        {
            await EnsureValidHeaderAsync(storedPath, cancellationToken);

            job = ImportJob.Create(Path.GetFileName(request.FileName), storedPath, request.Length, time.GetUtcNow().UtcDateTime);
            await jobs.AddAsync(job, cancellationToken);
        }
        catch
        {
            storage.Delete(storedPath);
            throw;
        }

        await queue.EnqueueAsync(job.Id, cancellationToken);
        logger.LogInformation("Dosya kuyruğa alındı: {TransactionNumber} ({FileName}, {Size} bayt)", job.TransactionNumber, job.FileName, job.FileSizeBytes);

        return new UploadResultDto(job.Id, job.TransactionNumber, job.FileName, job.Status,
            "Dosya başarıyla yüklendi ve işlenmek üzere kuyruğa alındı. Durumu işlem numarası ile takip edebilirsiniz.");
    }

    public async Task<ImportJobDto> GetByIdAsync(Guid id, CancellationToken cancellationToken)
        => ImportJobDto.From(await GetJobAsync(id, cancellationToken));

    public async Task<ImportJobDto> GetByTransactionNumberAsync(string transactionNumber, CancellationToken cancellationToken)
    {
        var job = await jobs.GetByTransactionNumberAsync(transactionNumber.Trim(), cancellationToken)
                  ?? throw new NotFoundException($"'{transactionNumber}' işlem numaralı aktarım bulunamadı.");
        return ImportJobDto.From(job);
    }

    public async Task<PagedResult<ImportJobDto>> ListAsync(ImportJobQuery query, CancellationToken cancellationToken)
    {
        var page = await jobs.ListAsync(query, cancellationToken);
        return new PagedResult<ImportJobDto>(page.Items.Select(ImportJobDto.From).ToList(), page.Page, page.PageSize, page.TotalCount);
    }

    public async Task<ImportSummaryDto> GetSummaryAsync(Guid id, CancellationToken cancellationToken)
    {
        var job = await GetJobAsync(id, cancellationToken);
        var counts = await errors.CountByTypeAsync(id, cancellationToken);

        var total = job.TotalRecords;
        double Rate(long value) => total == 0 ? 0 : Math.Round(value * 100d / total, 2);

        double? durationSeconds = job.Duration is { } d ? Math.Round(d.TotalSeconds, 2) : null;
        double? perSecond = durationSeconds is > 0 ? Math.Round(job.ProcessedRecords / durationSeconds.Value, 1) : null;

        var errorsByType = Enum.GetValues<ImportErrorType>()
            .ToDictionary(t => t.ToString(), t => counts.TryGetValue(t, out var c) ? c : 0L);

        return new ImportSummaryDto(
            job.Id, job.TransactionNumber, job.FileName, job.Status,
            job.UploadedAt, job.StartedAt, job.CompletedAt, durationSeconds,
            job.TotalRecords, job.ProcessedRecords, job.SuccessfulRecords, job.FailedRecords, job.DuplicateRecords,
            Rate(job.SuccessfulRecords), Rate(job.FailedRecords), Rate(job.DuplicateRecords), perSecond,
            errorsByType,
            BuildSummaryText(job));
    }

    public async Task<PagedResult<ImportErrorDto>> GetErrorsAsync(Guid id, ImportErrorQuery query, CancellationToken cancellationToken)
    {
        await GetJobAsync(id, cancellationToken);
        var page = await errors.ListAsync(id, query, cancellationToken);
        return new PagedResult<ImportErrorDto>(page.Items.Select(ImportErrorDto.From).ToList(), page.Page, page.PageSize, page.TotalCount);
    }

    public async Task<ErrorReportExport> CreateErrorReportAsync(Guid id, CancellationToken cancellationToken)
    {
        var job = await GetJobAsync(id, cancellationToken);
        var fileName = $"hata-raporu-{job.TransactionNumber}.csv";
        return new ErrorReportExport(fileName, (output, ct) => reportWriter.WriteAsync(job.Id, output, ct));
    }

    private async Task<ImportJob> GetJobAsync(Guid id, CancellationToken cancellationToken)
        => await jobs.GetByIdAsync(id, cancellationToken)
           ?? throw new NotFoundException($"'{id}' kimlikli aktarım işlemi bulunamadı.");

    /// <summary>Başlık satırını okuyup beklenen kolonların varlığını kontrol eder.</summary>
    private async Task EnsureValidHeaderAsync(string storedPath, CancellationToken cancellationToken)
    {
        await using var stream = storage.OpenRead(storedPath);
        await foreach (var row in csvReader.ReadAsync(stream, cancellationToken))
        {
            CustomerCsvSchema.CreateMap(row.Fields);
            return;
        }

        throw new FileValidationException("Dosya boş; başlık satırı bulunamadı.");
    }

    private static string BuildSummaryText(ImportJob job) => job.Status switch
    {
        ImportStatus.Pending => "Dosya işlenmek üzere kuyrukta bekliyor.",
        ImportStatus.Processing => $"Dosya işleniyor. Şu ana kadar {job.TotalRecords:N0} kayıt okundu, {job.SuccessfulRecords:N0} kayıt aktarıldı.",
        ImportStatus.Completed => $"Tüm kayıtlar ({job.SuccessfulRecords:N0}) başarıyla aktarıldı.",
        ImportStatus.PartiallyCompleted =>
            $"{job.TotalRecords:N0} kayıttan {job.SuccessfulRecords:N0} tanesi aktarıldı; {job.FailedRecords:N0} hatalı ve {job.DuplicateRecords:N0} mükerrer kayıt aktarılmadı. Ayrıntılar için hata raporunu inceleyiniz.",
        ImportStatus.Failed => $"İşlem başarısız: {job.FailureReason}",
        _ => job.Status.ToString()
    };
}
