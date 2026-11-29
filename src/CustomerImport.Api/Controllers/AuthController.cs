using CustomerImport.Application.Dtos;
using CustomerImport.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CustomerImport.Api.Controllers;

/// <summary>
/// Kimlik doğrulama: kullanıcı girişi ve oturum bilgisi.
/// </summary>
[ApiController]
[Route("api/auth")]
[Produces("application/json")]
[Tags("Kimlik Doğrulama")]
public sealed class AuthController(IAuthService authService) : ControllerBase
{
    /// <summary>
    /// Kullanıcı adı ve parola ile giriş yapar, JWT erişim belirteci (token) döner.
    /// </summary>
    /// <remarks>
    /// Dönen `accessToken` değeri diğer tüm isteklerde şu başlıkla gönderilmelidir:
    ///
    ///     Authorization: Bearer {accessToken}
    ///
    /// Swagger'da sağ üstteki **Authorize** düğmesine yalnızca token değerini yapıştırmanız yeterlidir.
    ///
    /// Varsayılan (geliştirme) kullanıcıları:
    /// - `admin` / `Admin123!` — rol: **Admin** (tüm işlemler + müşteri verisi)
    /// - `kullanici` / `Kullanici123!` — rol: **User** (dosya yükleme, takip, hata raporu)
    /// </remarks>
    /// <param name="request">Kullanıcı adı ve parola.</param>
    /// <response code="200">Giriş başarılı; token döner.</response>
    /// <response code="401">Kullanıcı adı veya parola hatalı.</response>
    [HttpPost("login")]
    [AllowAnonymous]
    [Consumes("application/json")]
    [ProducesResponseType<LoginResultDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    public ActionResult<LoginResultDto> Login([FromBody] LoginRequest request)
        => Ok(authService.Login(request));

    /// <summary>
    /// Oturum açmış kullanıcının bilgilerini getirir.
    /// </summary>
    /// <response code="200">Kullanıcı bilgisi.</response>
    /// <response code="401">Geçerli bir token gönderilmedi.</response>
    [HttpGet("me")]
    [Authorize]
    [ProducesResponseType<CurrentUserDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public ActionResult<CurrentUserDto> Me()
        => Ok(new CurrentUserDto(
            User.FindFirst("name")?.Value ?? string.Empty,
            User.FindFirst("display_name")?.Value ?? string.Empty,
            User.FindFirst("role")?.Value ?? string.Empty));
}
