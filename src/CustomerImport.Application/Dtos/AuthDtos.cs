namespace CustomerImport.Application.Dtos;

/// <summary>Giriş isteği.</summary>
/// <param name="UserName">Kullanıcı adı.</param>
/// <param name="Password">Parola.</param>
public sealed record LoginRequest(string UserName, string Password);

/// <summary>Başarılı giriş sonucu.</summary>
/// <param name="AccessToken">İsteklerde "Authorization: Bearer {token}" başlığıyla gönderilecek JWT.</param>
/// <param name="TokenType">Belirteç türü (her zaman "Bearer").</param>
/// <param name="ExpiresAt">Belirtecin geçerlilik bitiş zamanı (UTC).</param>
/// <param name="UserName">Kullanıcı adı.</param>
/// <param name="DisplayName">Görünen ad.</param>
/// <param name="Role">Rol (Admin veya User).</param>
public sealed record LoginResultDto(string AccessToken, string TokenType, DateTime ExpiresAt, string UserName, string DisplayName, string Role);

/// <summary>Oturum açmış kullanıcı.</summary>
public sealed record CurrentUserDto(string UserName, string DisplayName, string Role);
