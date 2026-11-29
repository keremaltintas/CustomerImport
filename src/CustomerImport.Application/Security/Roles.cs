namespace CustomerImport.Application.Security;

/// <summary>
/// Kullanıcı rolleri.
/// <list type="bullet">
/// <item><b>Admin</b>: Tüm işlemler + merkezi müşteri verisinin görüntülenmesi.</item>
/// <item><b>User</b>: Dosya yükleme, aktarım takibi ve hata raporları.</item>
/// </list>
/// </summary>
public static class Roles
{
    public const string Admin = "Admin";
    public const string User = "User";
}
