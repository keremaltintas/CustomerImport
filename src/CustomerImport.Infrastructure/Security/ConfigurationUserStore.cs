using CustomerImport.Application.Abstractions.Security;
using Microsoft.Extensions.Options;

namespace CustomerImport.Infrastructure.Security;

/// <summary>
/// Kullanıcıları yapılandırmadan (appsettings.json → Security:Users) okur.
/// Kullanıcı sayısı arttığında veritabanı tabanlı bir <see cref="IUserStore"/> ile değiştirilebilir.
/// </summary>
public sealed class ConfigurationUserStore(IOptionsMonitor<SecurityOptions> options) : IUserStore
{
    public AppUser? FindByUserName(string userName)
    {
        var user = options.CurrentValue.Users
            .FirstOrDefault(u => string.Equals(u.UserName, userName, StringComparison.OrdinalIgnoreCase));

        return user is null
            ? null
            : new AppUser(user.UserName, string.IsNullOrWhiteSpace(user.DisplayName) ? user.UserName : user.DisplayName,
                user.Role, user.PasswordHash);
    }
}
