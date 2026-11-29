namespace CustomerImport.Application.Abstractions.Security;

/// <summary>Sisteme giriş yapabilen kullanıcı.</summary>
public sealed record AppUser(string UserName, string DisplayName, string Role, string PasswordHash);

/// <summary>Kullanıcıların tutulduğu kaynak (yapılandırma, veritabanı, LDAP vb.).</summary>
public interface IUserStore
{
    AppUser? FindByUserName(string userName);
}

/// <summary>Parolaların geri döndürülemez şekilde özetlenmesi ve doğrulanması.</summary>
public interface IPasswordHasher
{
    string Hash(string password);
    bool Verify(string password, string passwordHash);
}

/// <summary>Kimliği doğrulanmış kullanıcı için erişim belirteci (token) üretir.</summary>
public interface ITokenService
{
    AccessToken CreateToken(AppUser user);
}

public sealed record AccessToken(string Token, DateTime ExpiresAt);
