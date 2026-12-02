using CustomerImport.Application.Common;
using CustomerImport.Application.Dtos;
using CustomerImport.Domain.Enums;
using CustomerImport.IntegrationTests.Infrastructure;

namespace CustomerImport.IntegrationTests;

/// <summary>
/// samples/musteriler-10000.csv (10.000 kayıt, %5 bilerek hatalı/mükerrer) dosyasının
/// partiler halinde (SqlBulkCopy) gerçek SQL Server'a aktarılması.
/// </summary>
[Collection(IntegrationTestCollection.Name)]
public sealed class LargeFileImportTests(SqlServerFixture sql) : IAsyncLifetime
{
    private const string SampleFile = "musteriler-10000.csv";

    // Dosyadaki beklenen dağılım (README → "Örnek veri" bölümü)
    private const int Total = 10_000;
    private const int Successful = 9_502;
    private const int ValidationErrors = 347;
    private const int FormatErrors = 72;
    private const int Duplicates = 79;

    private ApiTestHost _api = null!;

    public Task InitializeAsync()
    {
        _api = sql.StartApi();
        return Task.CompletedTask;
    }

    public async Task DisposeAsync() => await _api.DisposeAsync();

    [Fact]
    public async Task On_bin_kayitlik_dosya_partiler_halinde_aktarilir_ve_sayaclar_dogrudur()
    {
        var client = await _api.CreateAdminClientAsync();

        var upload = await client.UploadSampleAsync(SampleFile);
        var job = await client.WaitForCompletionAsync(upload.ImportJobId, TimeSpan.FromMinutes(5));

        Assert.Equal(ImportStatus.PartiallyCompleted, job.Status);
        Assert.Equal(Total, job.TotalRecords);
        Assert.Equal(Successful, job.SuccessfulRecords);
        Assert.Equal(ValidationErrors + FormatErrors, job.FailedRecords);
        Assert.Equal(Duplicates, job.DuplicateRecords);
        Assert.Equal(Total, job.SuccessfulRecords + job.FailedRecords + job.DuplicateRecords);

        var summary = await client.GetJsonAsync<ImportSummaryDto>($"/api/imports/{upload.ImportJobId}/summary");
        Assert.Equal(ValidationErrors, summary.ErrorsByType["Validation"]);
        Assert.Equal(FormatErrors, summary.ErrorsByType["Format"]);
        Assert.Equal(Duplicates, summary.ErrorsByType["Duplicate"]);
        Assert.Equal(95.02, summary.SuccessRate);

        // Veritabanındaki satır sayısı API'nin raporladığıyla aynı
        var customers = await client.GetJsonAsync<PagedResult<CustomerDto>>($"/api/customers?importJobId={upload.ImportJobId}&pageSize=1");
        Assert.Equal(Successful, customers.TotalCount);

        var errors = await client.GetJsonAsync<PagedResult<ImportErrorDto>>($"/api/imports/{upload.ImportJobId}/errors?pageSize=1");
        Assert.Equal(Total - Successful, errors.TotalCount);
    }
}
