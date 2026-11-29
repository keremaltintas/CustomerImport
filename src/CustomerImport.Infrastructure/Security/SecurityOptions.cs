using System.Text;
using Microsoft.IdentityModel.Tokens;

namespace CustomerImport.Infrastructure.Security;

/// <summary>
/// Kimlik doğrulama ayarları (appsettings.json → "Security").
/// Canlı ortamda imzalama anahtarı ve kullanıcı parolaları ortam değişkeni veya User Secrets ile verilmelidir.
/// </summary>
public sealed class SecurityOptions
{
    public const string SectionName = "Security";

    public JwtOptions Jwt { get; set; } = new();

    /// <summary>Sisteme giriş yapabilecek kullanıcılar.</summary>
    public List<UserOptions> Users { get; set; } = [];
}

public sealed class JwtOptions
{
    /// <summary>HS256 için en az 32 karakter (256 bit) olmalıdır.</summary>
    public const int MinSigningKeyLength = 32;

    public string Issuer { get; set; } = "CustomerImport";
    public string Audience { get; set; } = "CustomerImport.Clients";
    public string SigningKey { get; set; } = string.Empty;
    public int ExpiryMinutes { get; set; } = 480;

    public SymmetricSecurityKey CreateSigningKey()
    {
        var bytes = Encoding.UTF8.GetBytes(SigningKey ?? string.Empty);
        if (bytes.Length < MinSigningKeyLength)
            throw new InvalidOperationException(
                $"'Security:Jwt:SigningKey' ayarı en az {MinSigningKeyLength} karakter olmalıdır.");
        return new SymmetricSecurityKey(bytes);
    }
}

public sealed class UserOptions
{
    public string UserName { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public string Role { get; set; } = string.Empty;

    /// <summary>PBKDF2 parola özeti. Üretmek için: tools/CustomerImport.PasswordHashTool</summary>
    public string PasswordHash { get; set; } = string.Empty;
}
