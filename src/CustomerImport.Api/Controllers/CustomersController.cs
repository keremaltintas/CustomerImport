using CustomerImport.Application.Common;
using CustomerImport.Application.Dtos;
using CustomerImport.Application.Security;
using CustomerImport.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CustomerImport.Api.Controllers;

/// <summary>
/// Merkezi müşteri veritabanına aktarılmış kayıtların sorgulanması.
/// Kişisel veri (T.C. kimlik no vb.) içerdiği için yalnızca <b>Admin</b> rolü erişebilir.
/// </summary>
[ApiController]
[Authorize(Roles = Roles.Admin)]
[Route("api/customers")]
[Produces("application/json")]
[Tags("Müşteriler")]
public sealed class CustomersController(ICustomerQueryService customerQueryService) : ControllerBase
{
    /// <summary>
    /// Aktarılmış müşterileri sayfalı olarak listeler.
    /// </summary>
    /// <remarks>
    /// `search` parametresi müşteri no, T.C. kimlik no ve e-posta için tam eşleşme;
    /// ad ve soyad için "ile başlayan" araması yapar. `importJobId` ile belirli bir dosyadan
    /// gelen müşteriler listelenebilir.
    /// </remarks>
    /// <param name="query">Sayfalama ve arama parametreleri.</param>
    /// <param name="cancellationToken">İptal belirteci.</param>
    /// <response code="200">Müşteri listesi.</response>
    [HttpGet]
    [ProducesResponseType<PagedResult<CustomerDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResult<CustomerDto>>> List([FromQuery] CustomerQuery query, CancellationToken cancellationToken)
        => Ok(await customerQueryService.ListAsync(query, cancellationToken));

    /// <summary>
    /// Müşteriyi müşteri numarası ile getirir.
    /// </summary>
    /// <param name="customerNumber">Müşteri numarası (CSV: Customer ID).</param>
    /// <param name="cancellationToken">İptal belirteci.</param>
    /// <response code="200">Müşteri bilgisi.</response>
    /// <response code="404">Müşteri bulunamadı.</response>
    [HttpGet("{customerNumber}")]
    [ProducesResponseType<CustomerDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<CustomerDto>> GetByCustomerNumber(string customerNumber, CancellationToken cancellationToken)
        => Ok(await customerQueryService.GetByCustomerNumberAsync(customerNumber, cancellationToken));
}
