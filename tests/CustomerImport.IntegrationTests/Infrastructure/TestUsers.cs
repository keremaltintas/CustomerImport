using CustomerImport.Infrastructure.Security;

namespace CustomerImport.IntegrationTests.Infrastructure;

/// <summary>
/// Testlerde kullanılan kullanıcılar. Parola özetleri appsettings.Development.json'daki
/// geliştirme kullanıcılarıyla aynıdır (admin / Admin123!, kullanici / Kullanici123!).
/// </summary>
public static class TestUsers
{
    public const string SigningKey = "integration-test-imzalama-anahtari-0123456789abcdef";

    public const string AdminUserName = "admin";
    public const string AdminPassword = "Admin123!";
    public const string UserUserName = "kullanici";
    public const string UserPassword = "Kullanici123!";

    public static List<UserOptions> All =>
    [
        new()
        {
            UserName = AdminUserName,
            DisplayName = "Sistem Yöneticisi",
            Role = "Admin",
            PasswordHash = "PBKDF2-SHA256$100000$P9DrEpAqv9ha2PQiOJ9qCg==$QMSdmvlO0yWxEDkod+y5o9Mcn5neMUtXRkoLuCpPMxY="
        },
        new()
        {
            UserName = UserUserName,
            DisplayName = "Aktarım Operatörü",
            Role = "User",
            PasswordHash = "PBKDF2-SHA256$100000$nSqfRobyA8RbJ79D0R3KXQ==$ca7IfA6O8CDmyase4Ypm6jDbuQAjib0jH6NnhZVm2mU="
        }
    ];
}
