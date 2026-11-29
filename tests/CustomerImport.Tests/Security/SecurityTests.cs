using CustomerImport.Application.Abstractions.Security;
using CustomerImport.Application.Common.Exceptions;
using CustomerImport.Application.Dtos;
using CustomerImport.Application.Services;
using CustomerImport.Infrastructure.Security;
using CustomerImport.Tests.TestHelpers;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.Extensions.Options;

namespace CustomerImport.Tests.Security;

public sealed class Pbkdf2PasswordHasherTests
{
    private readonly Pbkdf2PasswordHasher _hasher = new();

    [Fact]
    public void Uretilen_ozet_dogru_parolayla_dogrulanir()
    {
        var hash = _hasher.Hash("Gizli123!");

        Assert.StartsWith("PBKDF2-SHA256$100000$", hash);
        Assert.True(_hasher.Verify("Gizli123!", hash));
        Assert.False(_hasher.Verify("gizli123!", hash));
    }

    [Fact]
    public void Ayni_parola_her_seferinde_farkli_tuzla_ozetlenir()
        => Assert.NotEqual(_hasher.Hash("Gizli123!"), _hasher.Hash("Gizli123!"));

    [Fact]
    public void Appsettings_icindeki_varsayilan_admin_ozeti_dogrulanir()
        => Assert.True(_hasher.Verify("Admin123!",
            "PBKDF2-SHA256$100000$P9DrEpAqv9ha2PQiOJ9qCg==$QMSdmvlO0yWxEDkod+y5o9Mcn5neMUtXRkoLuCpPMxY="));

    [Theory]
    [InlineData("")]
    [InlineData("duz-metin")]
    [InlineData("PBKDF2-SHA256$abc$xx$yy")]
    [InlineData("MD5$1$AAAA$BBBB")]
    public void Gecersiz_ozet_bicimi_reddedilir(string hash)
        => Assert.False(_hasher.Verify("Admin123!", hash));
}

public sealed class JwtTokenServiceTests
{
    private static readonly SecurityOptions Security = new()
    {
        Jwt = new JwtOptions { SigningKey = new string('k', 48), Issuer = "test-issuer", Audience = "test-audience", ExpiryMinutes = 60 }
    };

    [Fact]
    public async Task Uretilen_token_dogrulanir_ve_rol_bilgisini_tasir()
    {
        var now = DateTimeOffset.UtcNow;
        var service = new JwtTokenService(Options.Create(Security), new FixedTimeProvider(now));

        var token = service.CreateToken(new AppUser("admin", "Yönetici", "Admin", "x"));
        var result = await new JsonWebTokenHandler().ValidateTokenAsync(token.Token, JwtTokenService.CreateValidationParameters(Security.Jwt));

        Assert.True(result.IsValid, result.Exception?.Message);
        Assert.Equal("admin", result.ClaimsIdentity.Name);
        Assert.True(new System.Security.Claims.ClaimsPrincipal(result.ClaimsIdentity).IsInRole("Admin"));
        Assert.Equal(now.UtcDateTime.AddMinutes(60), token.ExpiresAt);
    }

    [Fact]
    public void Kisa_imzalama_anahtari_kabul_edilmez()
        => Assert.Throws<InvalidOperationException>(() => new JwtOptions { SigningKey = "kisa" }.CreateSigningKey());
}

public sealed class AuthServiceTests
{
    private sealed class FakeUserStore(params AppUser[] users) : IUserStore
    {
        public AppUser? FindByUserName(string userName)
            => users.FirstOrDefault(u => string.Equals(u.UserName, userName, StringComparison.OrdinalIgnoreCase));
    }

    private sealed class FakeTokenService : ITokenService
    {
        public AccessToken CreateToken(AppUser user) => new($"token-{user.UserName}", DateTime.UtcNow.AddHours(1));
    }

    private static AuthService CreateService()
    {
        var hasher = new Pbkdf2PasswordHasher();
        var store = new FakeUserStore(new AppUser("admin", "Yönetici", "Admin", hasher.Hash("Admin123!")));
        return new AuthService(store, hasher, new FakeTokenService(), NullLogger<AuthService>.Instance);
    }

    [Fact]
    public void Dogru_bilgilerle_giris_yapilir()
    {
        var result = CreateService().Login(new LoginRequest(" ADMIN ", "Admin123!"));

        Assert.Equal("token-admin", result.AccessToken);
        Assert.Equal("Bearer", result.TokenType);
        Assert.Equal("Admin", result.Role);
    }

    [Theory]
    [InlineData("admin", "yanlis")]
    [InlineData("olmayan", "Admin123!")]
    [InlineData("", "Admin123!")]
    [InlineData("admin", "")]
    public void Hatali_bilgilerle_giris_reddedilir(string userName, string password)
        => Assert.Throws<UnauthorizedException>(() => CreateService().Login(new LoginRequest(userName, password)));
}
