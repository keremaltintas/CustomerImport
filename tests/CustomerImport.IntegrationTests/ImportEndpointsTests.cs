using System.Net;
using System.Net.Http.Json;
using System.Text;
using CustomerImport.Application.Common;
using CustomerImport.Application.Dtos;
using CustomerImport.Domain.Enums;
using CustomerImport.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Mvc;

namespace CustomerImport.IntegrationTests;

/// <summary>
/// Dosya yükleme → kuyruk → arka plan işleme → SQL Server'a toplu yazım → raporlama akışının
/// API üzerinden uçtan uca testi.
/// </summary>
[Collection(IntegrationTestCollection.Name)]
public sealed class ImportEndpointsTests(SqlServerFixture sql) : IAsyncLifetime
{
    private const string SampleFile = "ornek-musteriler.csv";

    private ApiTestHost _api = null!;
    private HttpClient _client = null!;

    public async Task InitializeAsync()
    {
        _api = sql.StartApi();
        _client = await _api.CreateAdminClientAsync();
    }

    public async Task DisposeAsync() => await _api.DisposeAsync();

    [Fact]
    public async Task Ornek_dosya_islenir_gecerli_kayitlar_aktarilir_hatalar_satir_numarasiyla_raporlanir()
    {
        // Yükleme: 202 Accepted, işlem numarası ve Location başlığı döner
        var response = await _client.UploadAsync(SampleFile, await File.ReadAllBytesAsync(HttpClientExtensions.SamplePath(SampleFile)));
        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        Assert.NotNull(response.Headers.Location);

        var upload = (await response.Content.ReadFromJsonAsync<UploadResultDto>(Json.Options))!;
        Assert.Equal(ImportStatus.Pending, upload.Status);
        Assert.StartsWith("IMP-", upload.TransactionNumber);

        // Arka plan işleme
        var job = await _client.WaitForCompletionAsync(upload.ImportJobId);
        Assert.Equal(ImportStatus.PartiallyCompleted, job.Status);
        Assert.Equal(14, job.TotalRecords);
        Assert.Equal(5, job.SuccessfulRecords);
        Assert.Equal(7, job.FailedRecords);
        Assert.Equal(2, job.DuplicateRecords);
        Assert.NotNull(job.CompletedAt);

        // İşlem numarası ile sorgu
        var byTransaction = await _client.GetJsonAsync<ImportJobDto>($"/api/imports/by-transaction/{upload.TransactionNumber}");
        Assert.Equal(upload.ImportJobId, byTransaction.Id);

        // Özet: hata türlerine göre dağılım
        var summary = await _client.GetJsonAsync<ImportSummaryDto>($"/api/imports/{upload.ImportJobId}/summary");
        Assert.Equal(1, summary.ErrorsByType["Format"]);
        Assert.Equal(6, summary.ErrorsByType["Validation"]);
        Assert.Equal(2, summary.ErrorsByType["Duplicate"]);

        // Hatalı kayıtlar: satır numaraları (başlık = 1)
        var errors = await _client.GetJsonAsync<PagedResult<ImportErrorDto>>($"/api/imports/{upload.ImportJobId}/errors?pageSize=100");
        Assert.Equal(9, errors.TotalCount);
        Assert.Equal(new long[] { 5, 6, 7, 8, 9, 10, 11, 13, 14 }, errors.Items.Select(e => e.RowNumber).Order().ToArray());
        Assert.Equal(ImportErrorType.Format, errors.Items.Single(e => e.RowNumber == 14).ErrorType);
        Assert.All(errors.Items.Where(e => e.RowNumber is 8 or 9), e => Assert.Equal(ImportErrorType.Duplicate, e.ErrorType));

        // Veritabanına yalnızca geçerli kayıtlar yazıldı
        var customers = await _client.GetJsonAsync<PagedResult<CustomerDto>>($"/api/customers?importJobId={upload.ImportJobId}&pageSize=100");
        Assert.Equal(5, customers.TotalCount);
        Assert.Equal(
            new[] { "CUST-0001", "CUST-0002", "CUST-0003", "CUST-0011", "CUST-0014" },
            customers.Items.Select(c => c.CustomerNumber).Order().ToArray());

        // Normalizasyon: telefon +90 biçiminde saklanır
        var ahmet = await _client.GetJsonAsync<CustomerDto>("/api/customers/CUST-0001");
        Assert.Equal("+905321112233", ahmet.Phone);

        // Hata raporu CSV olarak indirilir
        var export = await _client.GetAsync($"/api/imports/{upload.ImportJobId}/errors/export");
        Assert.Equal(HttpStatusCode.OK, export.StatusCode);
        Assert.Equal("text/csv", export.Content.Headers.ContentType?.MediaType);
        var report = await export.Content.ReadAsStringAsync();
        Assert.Contains("CUST-0004", report);
        Assert.Contains("CUST-0013", report);
    }

    [Fact]
    public async Task Ayni_dosya_tekrar_yuklenirse_kayitlar_veritabaninda_mukerrer_sayilir_ve_eklenmez()
    {
        var first = await _client.UploadSampleAsync(SampleFile);
        await _client.WaitForCompletionAsync(first.ImportJobId);

        var second = await _client.UploadSampleAsync(SampleFile);
        var job = await _client.WaitForCompletionAsync(second.ImportJobId);

        Assert.NotEqual(first.TransactionNumber, second.TransactionNumber);
        Assert.Equal(ImportStatus.Failed, job.Status); // hiçbir yeni kayıt aktarılamadı
        Assert.Equal(0, job.SuccessfulRecords);
        Assert.Equal(7, job.FailedRecords);
        Assert.Equal(7, job.DuplicateRecords);     // 2 dosya içi + 5 veritabanında

        var duplicates = await _client.GetJsonAsync<PagedResult<ImportErrorDto>>(
            $"/api/imports/{second.ImportJobId}/errors?errorType=Duplicate&pageSize=100");
        Assert.Equal(7, duplicates.TotalCount);
        Assert.Equal(5, duplicates.Items.Count(e => e.ErrorMessage.StartsWith("Veritabanında", StringComparison.Ordinal)));

        // Müşteri tablosunda toplamda hâlâ 5 kayıt var
        var customers = await _client.GetJsonAsync<PagedResult<CustomerDto>>("/api/customers?pageSize=1");
        Assert.Equal(5, customers.TotalCount);

        // Geçmiş listesi iki işlemi de gösterir
        var history = await _client.GetJsonAsync<PagedResult<ImportJobDto>>("/api/imports");
        Assert.Equal(2, history.TotalCount);
    }

    [Fact]
    public async Task Csv_olmayan_dosya_400_ile_reddedilir_ve_islem_olusturulmaz()
    {
        var response = await _client.UploadAsync("musteriler.txt", Encoding.UTF8.GetBytes("deneme"), "text/plain");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(Json.Options);
        Assert.Equal("Dosya doğrulama hatası", problem!.Title);

        var history = await _client.GetJsonAsync<PagedResult<ImportJobDto>>("/api/imports");
        Assert.Equal(0, history.TotalCount);
    }

    [Fact]
    public async Task Zorunlu_kolonlari_eksik_dosya_yukleme_aninda_400_ile_reddedilir()
    {
        var content = Encoding.UTF8.GetBytes("Kolon1,Kolon2,Kolon3\r\n1,2,3\r\n");

        var response = await _client.UploadAsync("eksik-kolon.csv", content);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var history = await _client.GetJsonAsync<PagedResult<ImportJobDto>>("/api/imports");
        Assert.Equal(0, history.TotalCount);
    }

    [Fact]
    public async Task Bos_dosya_400_ile_reddedilir()
    {
        var response = await _client.UploadAsync("bos.csv", []);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Olmayan_islem_icin_404_doner()
    {
        var response = await _client.GetAsync($"/api/imports/{Guid.NewGuid()}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}
