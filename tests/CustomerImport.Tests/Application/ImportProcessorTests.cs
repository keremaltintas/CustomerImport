using System.Text;
using CustomerImport.Application.Import.Processing;
using CustomerImport.Application.Import.Validation;
using CustomerImport.Application.Options;
using CustomerImport.Domain.Entities;
using CustomerImport.Domain.Enums;
using CustomerImport.Infrastructure.Csv;
using CustomerImport.Tests.TestHelpers;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace CustomerImport.Tests.Application;

public sealed class ImportProcessorTests
{
    private readonly InMemoryImportJobRepository _jobs = new();
    private readonly InMemoryCustomerRepository _customers = new();
    private readonly InMemoryImportErrorRepository _errors = new();
    private readonly InMemoryFileStorage _storage = new();

    private ImportProcessor CreateProcessor(int batchSize = 100, int maxRows = 1_000_000) => new(
        _jobs, _customers, _errors, _storage,
        new StreamingCsvReader(),
        new CustomerRecordValidator(DefaultValidationRules.Create(), FixedTimeProvider.Default),
        Options.Create(new ImportOptions { BatchSize = batchSize, MaxRowCount = maxRows }),
        FixedTimeProvider.Default,
        NullLogger<ImportProcessor>.Instance);

    private async Task<ImportJob> RunAsync(string csv, int batchSize = 100, int maxRows = 1_000_000)
    {
        var path = _storage.Add(csv);
        var job = ImportJob.Create("test.csv", path, Encoding.UTF8.GetByteCount(csv), DateTime.UtcNow);
        await _jobs.AddAsync(job, CancellationToken.None);

        await CreateProcessor(batchSize, maxRows).ProcessAsync(job.Id, CancellationToken.None);
        return _jobs.Jobs[job.Id];
    }

    private static string Csv(params string[] rows) => string.Join("\r\n", new[] { TestData.Header }.Concat(rows));

    [Fact]
    public async Task Tum_kayitlar_gecerliyse_hepsi_aktarilir_ve_Completed_olur()
    {
        var job = await RunAsync(Csv(
            TestData.Row("C1", TestData.NationalId(1), "a@example.com"),
            TestData.Row("C2", TestData.NationalId(2), "b@example.com")));

        Assert.Equal(ImportStatus.Completed, job.Status);
        Assert.Equal(2, job.TotalRecords);
        Assert.Equal(2, job.SuccessfulRecords);
        Assert.Equal(2, _customers.Customers.Count);
        Assert.Empty(_errors.Errors);
        Assert.NotNull(job.StartedAt);
        Assert.NotNull(job.CompletedAt);
    }

    [Fact]
    public async Task Hatali_ve_mukerrer_kayitlar_ayristirilir_ve_eklenmez()
    {
        _customers.Seed("MEVCUT-1", TestData.NationalId(500));

        var job = await RunAsync(Csv(
            TestData.Row("C1", TestData.NationalId(1)),                 // 2: geçerli
            TestData.Row("C2", TestData.NationalId(2), "hatali-eposta"), // 3: validasyon hatası
            TestData.Row("c1", TestData.NationalId(3)),                 // 4: dosya içi mükerrer (müşteri no, büyük/küçük harf duyarsız)
            TestData.Row("C4", TestData.NationalId(1)),                 // 5: dosya içi mükerrer (T.C. kimlik)
            TestData.Row("MEVCUT-1", TestData.NationalId(6)),           // 6: veritabanında mükerrer (müşteri no)
            TestData.Row("C7", TestData.NationalId(500)),               // 7: veritabanında mükerrer (T.C. kimlik)
            "C8,Eksik,Kolon",                                           // 8: format hatası
            TestData.Row("C9", TestData.NationalId(9))));               // 9: geçerli

        Assert.Equal(ImportStatus.PartiallyCompleted, job.Status);
        Assert.Equal(8, job.TotalRecords);
        Assert.Equal(2, job.SuccessfulRecords);
        Assert.Equal(2, job.FailedRecords);
        Assert.Equal(4, job.DuplicateRecords);
        Assert.Equal(8, job.ProcessedRecords);

        Assert.Equal(3, _customers.Customers.Count); // 1 mevcut + 2 yeni
        Assert.Equal(new long[] { 3, 4, 5, 6, 7, 8 }, _errors.Errors.Select(e => e.RowNumber).Order().ToArray());

        var byRow = _errors.Errors.ToDictionary(e => e.RowNumber);
        Assert.Equal(ImportErrorType.Validation, byRow[3].ErrorType);
        Assert.Equal(ImportErrorType.Duplicate, byRow[4].ErrorType);
        Assert.Contains("2. satırında", byRow[4].ErrorMessage);
        Assert.Equal(ImportErrorType.Duplicate, byRow[5].ErrorType);
        Assert.Contains("Veritabanında", byRow[6].ErrorMessage);
        Assert.Contains("Veritabanında", byRow[7].ErrorMessage);
        Assert.Equal(ImportErrorType.Format, byRow[8].ErrorType);
    }

    [Fact]
    public async Task Partiler_arasinda_da_mukerrer_kontrolu_yapilir()
    {
        // Parti büyüklüğü 100; 250 geçerli kayıt + ilk partideki kayıtların 3. partide tekrarı
        var rows = Enumerable.Range(1, 250).Select(i => TestData.Row($"C{i}", TestData.NationalId(i), $"u{i}@example.com")).ToList();
        rows.Add(TestData.Row("C5", TestData.NationalId(9999)));
        rows.Add(TestData.Row("YENI", TestData.NationalId(10)));

        var job = await RunAsync(Csv(rows.ToArray()), batchSize: 100);

        Assert.Equal(252, job.TotalRecords);
        Assert.Equal(250, job.SuccessfulRecords);
        Assert.Equal(2, job.DuplicateRecords);
        Assert.Equal(250, _customers.Customers.Count);
        Assert.Equal(3, _customers.BulkInsertCalls);
    }

    [Fact]
    public async Task Eksik_kolon_varsa_is_Failed_olur()
    {
        var job = await RunAsync("Customer ID,First Name\r\n1,Ali");

        Assert.Equal(ImportStatus.Failed, job.Status);
        Assert.Contains("eksik", job.FailureReason);
        Assert.Empty(_customers.Customers);
    }

    [Fact]
    public async Task Hicbir_kayit_aktarilamazsa_Failed_olur()
    {
        var job = await RunAsync(Csv(TestData.Row("C1", "123", "x")));

        Assert.Equal(ImportStatus.Failed, job.Status);
        Assert.Equal(1, job.FailedRecords);
        Assert.Single(_errors.Errors);
    }

    [Fact]
    public async Task Satir_siniri_asilirsa_is_Failed_olur()
    {
        var job = await RunAsync(Csv(
            TestData.Row("C1", TestData.NationalId(1)),
            TestData.Row("C2", TestData.NationalId(2)),
            TestData.Row("C3", TestData.NationalId(3))), maxRows: 2);

        Assert.Equal(ImportStatus.Failed, job.Status);
        Assert.Contains("en fazla kayıt", job.FailureReason);
    }

    [Fact]
    public async Task Pending_olmayan_is_tekrar_islenmez()
    {
        var job = await RunAsync(Csv(TestData.Row("C1", TestData.NationalId(1))));
        var updates = _jobs.UpdateCount;

        await CreateProcessor().ProcessAsync(job.Id, CancellationToken.None);

        Assert.Equal(updates, _jobs.UpdateCount);
        Assert.Single(_customers.Customers);
    }
}
