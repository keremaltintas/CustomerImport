using CustomerImport.Application.Common;
using CustomerImport.Application.Dtos;
using CustomerImport.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Net.Http.Headers;

namespace CustomerImport.Api.Controllers;

/// <summary>
/// CSV dosyası yükleme, aktarım durumunu takip etme ve hata raporlama işlemleri.
/// Tüm uç noktalar giriş yapmış kullanıcı (Admin veya User) gerektirir.
/// </summary>
[ApiController]
[Authorize]
[Route("api/imports")]
[Produces("application/json")]
[Tags("Aktarım İşlemleri")]
public sealed class ImportsController(IImportJobService importJobService) : ControllerBase
{
    /// <summary>
    /// CSV dosyası yükler ve arka planda işlenmek üzere kuyruğa alır.
    /// </summary>
    /// <remarks>
    /// Dosya boyutu, uzantısı (.csv), içerik türü ve başlık satırı (kolonlar) kontrol edilir.
    /// Kontrollerden geçen dosya kaydedilir, benzersiz bir **işlem numarası** üretilir ve dosya
    /// arka planda işlenmek üzere kuyruğa alınır. Uç nokta kayıtların işlenmesini **beklemez**;
    /// `202 Accepted` ile hemen döner. İşlem durumu dönen `importJobId` veya `transactionNumber`
    /// ile takip edilebilir.
    ///
    /// Beklenen kolonlar (sıra serbest, ayraç `,` `;` veya sekme olabilir):
    /// `Customer ID, First Name, Last Name, National ID, Email, Phone, Birth Date, Created Date`
    ///
    /// Örnek (curl):
    ///
    ///     curl -H "Authorization: Bearer {token}" -F "file=@musteriler.csv" https://localhost:7150/api/imports
    /// </remarks>
    /// <param name="file">Yüklenecek CSV dosyası (en fazla 1.000.000 satır).</param>
    /// <param name="cancellationToken">İptal belirteci.</param>
    /// <response code="202">Dosya kabul edildi ve kuyruğa alındı.</response>
    /// <response code="400">Dosya boş, formatı/uzantısı geçersiz, boyutu çok büyük veya zorunlu kolonlar eksik.</response>
    /// <response code="413">İstek boyutu sunucu sınırını aşıyor.</response>
    [HttpPost]
    [Consumes("multipart/form-data")]
    [ProducesResponseType<UploadResultDto>(StatusCodes.Status202Accepted)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status413PayloadTooLarge)]
    public async Task<ActionResult<UploadResultDto>> Upload(IFormFile file, CancellationToken cancellationToken)
    {
        var request = new FileUploadRequest(file.FileName, file.Length, file.ContentType, file.OpenReadStream);
        var result = await importJobService.UploadAsync(request, cancellationToken);
        return AcceptedAtAction(nameof(GetById), new { id = result.ImportJobId }, result);
    }

    /// <summary>
    /// Yüklenen dosyaların geçmişini sayfalı olarak listeler.
    /// </summary>
    /// <remarks>
    /// Kayıtlar yüklenme tarihine göre yeniden eskiye sıralanır. Duruma, dosya adına ve
    /// yüklenme tarih aralığına göre filtrelenebilir.
    ///
    /// Durum değerleri: `Pending`, `Processing`, `Completed`, `PartiallyCompleted`, `Failed`
    /// </remarks>
    /// <param name="query">Sayfalama ve filtre parametreleri.</param>
    /// <param name="cancellationToken">İptal belirteci.</param>
    /// <response code="200">Aktarım işlemleri listesi.</response>
    [HttpGet]
    [ProducesResponseType<PagedResult<ImportJobDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResult<ImportJobDto>>> List([FromQuery] ImportJobQuery query, CancellationToken cancellationToken)
        => Ok(await importJobService.ListAsync(query, cancellationToken));

    /// <summary>
    /// Aktarım işleminin anlık durumunu ve sayaçlarını getirir.
    /// </summary>
    /// <remarks>
    /// Dosya adı, yüklenme tarihi, toplam / işlenen / başarılı / hatalı / mükerrer kayıt sayıları,
    /// işlem durumu ve başlangıç-bitiş zamanlarını döner. İşlem sürerken sayaçlar her parti
    /// (varsayılan 5.000 kayıt) sonunda güncellenir; ilerlemeyi izlemek için periyodik olarak çağrılabilir.
    /// </remarks>
    /// <param name="id">Aktarım işlemi kimliği (importJobId).</param>
    /// <param name="cancellationToken">İptal belirteci.</param>
    /// <response code="200">İşlem bilgisi.</response>
    /// <response code="404">İşlem bulunamadı.</response>
    [HttpGet("{id:guid}")]
    [ProducesResponseType<ImportJobDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ImportJobDto>> GetById(Guid id, CancellationToken cancellationToken)
        => Ok(await importJobService.GetByIdAsync(id, cancellationToken));

    /// <summary>
    /// Aktarım işlemini benzersiz işlem numarası ile getirir.
    /// </summary>
    /// <param name="transactionNumber">İşlem numarası (ör. IMP-20261129-124501-3F9A1C2B).</param>
    /// <param name="cancellationToken">İptal belirteci.</param>
    /// <response code="200">İşlem bilgisi.</response>
    /// <response code="404">İşlem bulunamadı.</response>
    [HttpGet("by-transaction/{transactionNumber}")]
    [ProducesResponseType<ImportJobDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ImportJobDto>> GetByTransactionNumber(string transactionNumber, CancellationToken cancellationToken)
        => Ok(await importJobService.GetByTransactionNumberAsync(transactionNumber, cancellationToken));

    /// <summary>
    /// Aktarım işleminin sonuç özetini getirir.
    /// </summary>
    /// <remarks>
    /// Sayaçlara ek olarak başarı / hata / mükerrer oranlarını (%), işlem süresini,
    /// saniyedeki kayıt işleme hızını, hata türlerine göre dağılımı ve okunabilir bir özet metnini döner.
    /// </remarks>
    /// <param name="id">Aktarım işlemi kimliği.</param>
    /// <param name="cancellationToken">İptal belirteci.</param>
    /// <response code="200">İşlem özeti.</response>
    /// <response code="404">İşlem bulunamadı.</response>
    [HttpGet("{id:guid}/summary")]
    [ProducesResponseType<ImportSummaryDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ImportSummaryDto>> GetSummary(Guid id, CancellationToken cancellationToken)
        => Ok(await importJobService.GetSummaryAsync(id, cancellationToken));

    /// <summary>
    /// Aktarım işlemindeki hatalı ve mükerrer kayıtları sayfalı olarak listeler.
    /// </summary>
    /// <remarks>
    /// Her kayıt için dosyadaki **satır numarası** (başlık satırı = 1), hata türü, hata açıklaması
    /// ve satırın ham hali döner. Bir satırda birden fazla hata varsa açıklamalar ` | ` ile ayrılır.
    ///
    /// Hata türleri:
    /// - `Format`: Kolon sayısı uyuşmuyor veya tırnak kapatılmamış.
    /// - `Validation`: Zorunlu alan, T.C. kimlik, e-posta, telefon, tarih vb. kural ihlali.
    /// - `Duplicate`: Kayıt dosya içinde veya veritabanında zaten mevcut (eklenmedi).
    /// </remarks>
    /// <param name="id">Aktarım işlemi kimliği.</param>
    /// <param name="query">Sayfalama ve hata türü filtresi.</param>
    /// <param name="cancellationToken">İptal belirteci.</param>
    /// <response code="200">Hatalı kayıt listesi.</response>
    /// <response code="404">İşlem bulunamadı.</response>
    [HttpGet("{id:guid}/errors")]
    [ProducesResponseType<PagedResult<ImportErrorDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PagedResult<ImportErrorDto>>> GetErrors(Guid id, [FromQuery] ImportErrorQuery query, CancellationToken cancellationToken)
        => Ok(await importJobService.GetErrorsAsync(id, query, cancellationToken));

    /// <summary>
    /// Aktarım işleminin hata raporunu CSV dosyası olarak indirir.
    /// </summary>
    /// <remarks>
    /// Rapor; satır no, hata türü, hata açıklaması, müşteri no, T.C. kimlik no ve ham veri kolonlarını içerir.
    /// Excel uyumluluğu için UTF-8 (BOM) kodlaması ve `;` ayracı kullanılır. Rapor veritabanından akış
    /// halinde üretildiği için çok büyük hata listelerinde de bellek kullanımı sabit kalır.
    /// </remarks>
    /// <param name="id">Aktarım işlemi kimliği.</param>
    /// <param name="cancellationToken">İptal belirteci.</param>
    /// <response code="200">CSV dosyası (text/csv).</response>
    /// <response code="404">İşlem bulunamadı.</response>
    [HttpGet("{id:guid}/errors/export")]
    [Produces("text/csv", "application/problem+json")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task ExportErrors(Guid id, CancellationToken cancellationToken)
    {
        var export = await importJobService.CreateErrorReportAsync(id, cancellationToken);

        Response.StatusCode = StatusCodes.Status200OK;
        Response.ContentType = "text/csv; charset=utf-8";
        Response.Headers.ContentDisposition = new ContentDispositionHeaderValue("attachment")
        {
            FileName = export.FileName,
            FileNameStar = export.FileName
        }.ToString();

        await export.WriteToAsync(Response.Body, cancellationToken);
    }
}
