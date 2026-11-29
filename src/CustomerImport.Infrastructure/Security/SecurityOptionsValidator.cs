using CustomerImport.Application.Security;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace CustomerImport.Infrastructure.Security;

/// <summary>
/// Uygulama açılışında güvenlik ayarlarını doğrular. Hatalı veya eksik ayarla uygulama başlamaz
/// ve log'a hangi ayarın düzeltilmesi gerektiği yazılır.
/// <list type="bullet">
/// <item>İmzalama anahtarı en az 32 karakter olmalı.</item>
/// <item>Geliştirme anahtarı canlı ortamda kullanılamaz.</item>
/// <item>En az bir kullanıcı tanımlı olmalı; kullanıcı adları benzersiz, roller geçerli, parolalar PBKDF2 özeti olmalı.</item>
/// </list>
/// </summary>
public sealed class SecurityOptionsValidator(IHostEnvironment environment) : IValidateOptions<SecurityOptions>
{
    /// <summary>appsettings.Development.json içindeki geliştirme anahtarı. Canlı ortamda reddedilir.</summary>
    public const string DevelopmentSigningKey = "XaLEwUSVtrE18KPiIP2qBIFSZ6sMJVTzF5E3/4YC22rb9uaJoG4gPi2betYN8wbS";

    private static readonly string[] ValidRoles = [Roles.Admin, Roles.User];

    public ValidateOptionsResult Validate(string? name, SecurityOptions options)
    {
        var errors = new List<string>();
        var jwt = options.Jwt ?? new JwtOptions();

        if (string.IsNullOrWhiteSpace(jwt.SigningKey) || jwt.SigningKey.Length < JwtOptions.MinSigningKeyLength)
            errors.Add($"'Security:Jwt:SigningKey' en az {JwtOptions.MinSigningKeyLength} karakter olmalıdır " +
                       "(ortam değişkeni: Security__Jwt__SigningKey).");
        else if (!environment.IsDevelopment() && jwt.SigningKey == DevelopmentSigningKey)
            errors.Add("Geliştirme ortamına ait JWT imzalama anahtarı canlı ortamda kullanılamaz. " +
                       "'Security__Jwt__SigningKey' ortam değişkeniyle yeni bir anahtar verin.");

        if (string.IsNullOrWhiteSpace(jwt.Issuer)) errors.Add("'Security:Jwt:Issuer' boş olamaz.");
        if (string.IsNullOrWhiteSpace(jwt.Audience)) errors.Add("'Security:Jwt:Audience' boş olamaz.");
        if (jwt.ExpiryMinutes is < 1 or > 10_080)
            errors.Add("'Security:Jwt:ExpiryMinutes' 1 ile 10080 (7 gün) arasında olmalıdır.");

        var users = options.Users ?? [];
        if (users.Count == 0)
            errors.Add("'Security:Users' içinde en az bir kullanıcı tanımlanmalıdır " +
                       "(ör. Security__Users__0__UserName, Security__Users__0__Role, Security__Users__0__PasswordHash).");

        for (var i = 0; i < users.Count; i++)
        {
            var u = users[i];
            var label = string.IsNullOrWhiteSpace(u.UserName) ? $"Security:Users:{i}" : $"'{u.UserName}' kullanıcısı";

            if (string.IsNullOrWhiteSpace(u.UserName))
                errors.Add($"Security:Users:{i} için UserName boş olamaz.");
            if (!ValidRoles.Contains(u.Role))
                errors.Add($"{label}: Role '{u.Role}' geçersiz. Geçerli roller: {string.Join(", ", ValidRoles)}.");
            if (string.IsNullOrWhiteSpace(u.PasswordHash) || !u.PasswordHash.StartsWith(Pbkdf2PasswordHasher.Prefix + "$", StringComparison.Ordinal))
                errors.Add($"{label}: PasswordHash PBKDF2 özeti olmalıdır. Üretmek için: dotnet run --project tools/CustomerImport.PasswordHashTool -- \"Parola\"");
        }

        var duplicates = users.Where(u => !string.IsNullOrWhiteSpace(u.UserName))
            .GroupBy(u => u.UserName, StringComparer.OrdinalIgnoreCase)
            .Where(g => g.Count() > 1).Select(g => g.Key).ToList();
        if (duplicates.Count > 0)
            errors.Add($"Birden fazla kez tanımlanmış kullanıcı adı: {string.Join(", ", duplicates)}.");

        return errors.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(errors);
    }
}
