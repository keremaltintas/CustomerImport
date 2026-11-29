using CustomerImport.Application.Abstractions.Csv;
using CustomerImport.Application.Abstractions.Persistence;
using CustomerImport.Application.Abstractions.Storage;
using CustomerImport.Application.Common.Exceptions;
using CustomerImport.Application.Import.Schema;
using CustomerImport.Application.Import.Validation;
using CustomerImport.Application.Options;
using CustomerImport.Domain.Entities;
using CustomerImport.Domain.Enums;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CustomerImport.Application.Import.Processing;

public interface IImportProcessor
{
    /// <summary>Kuyruktan alınan aktarım işini baştan sona işler.</summary>
    Task ProcessAsync(Guid importJobId, CancellationToken cancellationToken);
}

/// <summary>
/// CSV dosyasını akış (streaming) halinde okuyup kayıtları doğrular, mükerrerleri ayıklar ve
/// geçerli kayıtları partiler halinde veritabanına aktarır.
///
/// Akış:
/// <code>
/// CSV satırı → Kolon eşleme (Format hatası?) → Validasyon (Validation hatası?)
///           → Dosya içi mükerrer kontrolü (Duplicate?) → Parti
/// Parti dolunca → Veritabanında mükerrer kontrolü (Duplicate?) → Toplu ekleme (bulk insert)
/// </code>
/// Dosyanın tamamı belleğe alınmaz; bellekte en fazla bir parti ve dosya içi mükerrer kontrolü
/// için anahtar sözlükleri tutulur.
/// </summary>
public sealed class ImportProcessor : IImportProcessor
{
    private readonly IImportJobRepository _jobs;
    private readonly ICustomerRepository _customers;
    private readonly IImportErrorRepository _errors;
    private readonly IFileStorage _storage;
    private readonly ICsvReader _csvReader;
    private readonly ICustomerRecordValidator _validator;
    private readonly ImportOptions _options;
    private readonly TimeProvider _time;
    private readonly ILogger<ImportProcessor> _logger;

    public ImportProcessor(
        IImportJobRepository jobs,
        ICustomerRepository customers,
        IImportErrorRepository errors,
        IFileStorage storage,
        ICsvReader csvReader,
        ICustomerRecordValidator validator,
        IOptions<ImportOptions> options,
        TimeProvider time,
        ILogger<ImportProcessor> logger)
    {
        _jobs = jobs;
        _customers = customers;
        _errors = errors;
        _storage = storage;
        _csvReader = csvReader;
        _validator = validator;
        _options = options.Value;
        _time = time;
        _logger = logger;
    }

    private DateTime UtcNow => _time.GetUtcNow().UtcDateTime;
    private int BatchSize => Math.Max(100, _options.BatchSize);

    public async Task ProcessAsync(Guid importJobId, CancellationToken cancellationToken)
    {
        var job = await _jobs.GetByIdAsync(importJobId, cancellationToken);
        if (job is null)
        {
            _logger.LogWarning("Aktarım işi bulunamadı: {ImportJobId}", importJobId);
            return;
        }

        if (job.Status != ImportStatus.Pending)
        {
            _logger.LogInformation("Aktarım işi {TransactionNumber} zaten {Status} durumunda, atlanıyor.", job.TransactionNumber, job.Status);
            return;
        }

        job.Start(UtcNow);
        await _jobs.UpdateAsync(job, cancellationToken);
        _logger.LogInformation("Aktarım başladı: {TransactionNumber} ({FileName})", job.TransactionNumber, job.FileName);

        var state = new ImportRunState();
        try
        {
            await ProcessFileAsync(job, state, cancellationToken);

            await FlushCustomersAsync(job, state, cancellationToken);
            await FlushErrorsAsync(state, cancellationToken);

            job.UpdateProgress(state.TotalRead, state.Successful, state.Failed, state.Duplicate);
            job.Complete(UtcNow);
            await _jobs.UpdateAsync(job, cancellationToken);

            _logger.LogInformation(
                "Aktarım bitti: {TransactionNumber} Durum={Status} Toplam={Total} Başarılı={Success} Hatalı={Failed} Mükerrer={Duplicate} Süre={Duration}",
                job.TransactionNumber, job.Status, job.TotalRecords, job.SuccessfulRecords, job.FailedRecords, job.DuplicateRecords, job.Duration);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            _logger.LogWarning("Aktarım iptal edildi: {TransactionNumber}", job.TransactionNumber);
            await FailSafelyAsync(job, state, "İşlem, uygulama kapatıldığı için yarıda kesildi. Dosyayı tekrar yükleyebilirsiniz; aktarılmış kayıtlar mükerrer olarak atlanacaktır.");
        }
        catch (FileValidationException ex)
        {
            _logger.LogWarning("Dosya geçersiz: {TransactionNumber} - {Message}", job.TransactionNumber, ex.Message);
            await FailSafelyAsync(job, state, ex.Message);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Aktarım sırasında beklenmeyen hata: {TransactionNumber}", job.TransactionNumber);
            await FailSafelyAsync(job, state, $"Beklenmeyen hata: {ex.Message}");
        }
    }

    private async Task ProcessFileAsync(ImportJob job, ImportRunState state, CancellationToken ct)
    {
        await using var stream = _storage.OpenRead(job.StoredFilePath);

        CsvColumnMap? map = null;
        await foreach (var row in _csvReader.ReadAsync(stream, ct))
        {
            if (map is null)
            {
                map = CustomerCsvSchema.CreateMap(row.Fields);
                continue;
            }

            state.TotalRead++;
            if (state.TotalRead > _options.MaxRowCount)
                throw new FileValidationException(
                    $"Dosya izin verilen en fazla kayıt sayısını ({_options.MaxRowCount:N0}) aşıyor. İlk {_options.MaxRowCount:N0} kayıt işlendi.");

            HandleRow(job, row, map, state);

            if (state.PendingCustomers.Count >= BatchSize)
                await FlushCustomersAsync(job, state, ct);

            if (state.PendingErrors.Count >= BatchSize)
                await FlushErrorsAsync(state, ct);
        }

        if (map is null)
            throw new FileValidationException("Dosya boş; başlık satırı bulunamadı.");
    }

    private void HandleRow(ImportJob job, CsvRow row, CsvColumnMap map, ImportRunState state)
    {
        if (row.IsMalformed)
        {
            AddError(job, state, row.LineNumber, ImportErrorType.Format,
                "Satır hatalı biçimlendirilmiş: kapatılmamış tırnak işareti (\") bulunuyor.", null, null, row.RawLine);
            return;
        }

        if (!map.TryCreateRecord(row, out var record, out var formatError))
        {
            AddError(job, state, row.LineNumber, ImportErrorType.Format, formatError!, null, null, row.RawLine);
            return;
        }

        var result = _validator.Validate(record!);
        if (!result.IsValid)
        {
            AddError(job, state, row.LineNumber, ImportErrorType.Validation,
                string.Join(" | ", result.Errors), record!.CustomerId, record.NationalId, row.RawLine);
            return;
        }

        var customer = result.Customer!;
        var nationalIdKey = long.Parse(customer.NationalId); // validasyondan geçtiği için 11 haneli rakam

        // Dosya içi mükerrer kontrolü
        var duplicateCustomerNo = state.SeenCustomerNumbers.TryGetValue(customer.CustomerNumber, out var firstRowByCustomerNo);
        var duplicateNationalId = state.SeenNationalIds.TryGetValue(nationalIdKey, out var firstRowByNationalId);
        if (duplicateCustomerNo || duplicateNationalId)
        {
            var reasons = new List<string>(2);
            if (duplicateCustomerNo)
                reasons.Add($"Müşteri No '{customer.CustomerNumber}' dosyanın {firstRowByCustomerNo}. satırında zaten mevcut");
            if (duplicateNationalId)
                reasons.Add($"T.C. Kimlik No '{customer.NationalId}' dosyanın {firstRowByNationalId}. satırında zaten mevcut");

            AddError(job, state, row.LineNumber, ImportErrorType.Duplicate,
                $"Dosya içinde mükerrer kayıt: {string.Join("; ", reasons)}.", customer.CustomerNumber, customer.NationalId, row.RawLine);
            return;
        }

        state.SeenCustomerNumbers[customer.CustomerNumber] = row.LineNumber;
        state.SeenNationalIds[nationalIdKey] = row.LineNumber;
        state.PendingCustomers.Add(new PendingCustomer(row.LineNumber, row.RawLine, customer));
    }

    /// <summary>
    /// Bekleyen partiyi veritabanındaki kayıtlarla karşılaştırır; mükerrer olanları hata olarak ayırır,
    /// kalanları toplu olarak ekler.
    /// </summary>
    private async Task FlushCustomersAsync(ImportJob job, ImportRunState state, CancellationToken ct)
    {
        if (state.PendingCustomers.Count == 0) return;

        var batch = state.PendingCustomers;
        var existing = await _customers.FindExistingKeysAsync(
            batch.Select(p => p.Customer.CustomerNumber).ToList(),
            batch.Select(p => p.Customer.NationalId).ToList(),
            ct);

        var now = UtcNow;
        var toInsert = new List<Customer>(batch.Count);
        foreach (var pending in batch)
        {
            var c = pending.Customer;
            var existsByCustomerNo = existing.CustomerNumbers.Contains(c.CustomerNumber);
            var existsByNationalId = existing.NationalIds.Contains(c.NationalId);

            if (existsByCustomerNo || existsByNationalId)
            {
                var reasons = new List<string>(2);
                if (existsByCustomerNo) reasons.Add($"Müşteri No '{c.CustomerNumber}' zaten kayıtlı");
                if (existsByNationalId) reasons.Add($"T.C. Kimlik No '{c.NationalId}' zaten kayıtlı");

                AddError(job, state, pending.RowNumber, ImportErrorType.Duplicate,
                    $"Veritabanında mükerrer kayıt: {string.Join("; ", reasons)}. Kayıt eklenmedi.", c.CustomerNumber, c.NationalId, pending.RawLine);
                continue;
            }

            toInsert.Add(new Customer(
                c.CustomerNumber, c.FirstName, c.LastName, c.NationalId, c.Email, c.Phone,
                c.BirthDate, c.RegisteredAt, job.Id, now));
        }

        await _customers.BulkInsertAsync(toInsert, ct);
        state.Successful += toInsert.Count;
        batch.Clear();

        await FlushErrorsAsync(state, ct);
        await ReportProgressAsync(job, state, ct);
    }

    private async Task FlushErrorsAsync(ImportRunState state, CancellationToken ct)
    {
        if (state.PendingErrors.Count == 0) return;

        await _errors.BulkInsertAsync(state.PendingErrors, ct);
        state.PendingErrors.Clear();
    }

    private async Task ReportProgressAsync(ImportJob job, ImportRunState state, CancellationToken ct)
    {
        job.UpdateProgress(state.TotalRead, state.Successful, state.Failed, state.Duplicate);
        await _jobs.UpdateAsync(job, ct);
    }

    private void AddError(ImportJob job, ImportRunState state, long rowNumber, ImportErrorType type,
        string message, string? customerNumber, string? nationalId, string? rawLine)
    {
        if (type == ImportErrorType.Duplicate) state.Duplicate++;
        else state.Failed++;

        state.PendingErrors.Add(new ImportError(job.Id, rowNumber, type, message, customerNumber, nationalId, rawLine, UtcNow));
    }

    /// <summary>
    /// Hata durumunda o ana kadarki hataları kaydedip işi Failed olarak işaretler.
    /// İptal belirteci kullanılmaz; uygulama kapanırken bile durumun kaydedilmesi hedeflenir.
    /// </summary>
    private async Task FailSafelyAsync(ImportJob job, ImportRunState state, string reason)
    {
        try
        {
            // Bekleyen geçerli kayıtlar aktarılmadı; sayaçlara yansıtılmaz.
            state.PendingCustomers.Clear();
            await FlushErrorsAsync(state, CancellationToken.None);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Hatalı kayıtlar kaydedilemedi: {TransactionNumber}", job.TransactionNumber);
        }

        try
        {
            if (job.Status == ImportStatus.Processing)
                job.UpdateProgress(state.TotalRead, state.Successful, state.Failed, state.Duplicate);
            job.Fail(reason, UtcNow);
            await _jobs.UpdateAsync(job, CancellationToken.None);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "İş durumu güncellenemedi: {TransactionNumber}", job.TransactionNumber);
        }
    }
}
