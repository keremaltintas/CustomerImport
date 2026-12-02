using CustomerImport.Infrastructure.Persistence;
using CustomerImport.Infrastructure.Security;
using CustomerImport.Infrastructure.Storage;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace CustomerImport.IntegrationTests.Infrastructure;

/// <summary>
/// API'yi bellekte (TestServer) çalıştırır. Uygulamanın kendi Program.cs'i, DI kayıtları, middleware'leri,
/// arka plan worker'ı, EF Core migration'ları ve SqlBulkCopy yazımı olduğu gibi kullanılır;
/// yalnızca bağlantı cümlesi, dosya klasörü ve test kullanıcıları değiştirilir.
/// </summary>
public sealed class CustomerImportApiFactory(string connectionString, string uploadRoot) : WebApplicationFactory<Program>
{
    public string ConnectionString { get; } = connectionString;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.UseSetting("ConnectionStrings:DefaultConnection", ConnectionString);
        builder.UseSetting("FileStorage:RootPath", uploadRoot);
        builder.UseSetting("Database:AutoMigrate", "true");

        builder.ConfigureLogging(logging => logging.SetMinimumLevel(LogLevel.Warning));

        builder.ConfigureTestServices(services =>
        {
            // Program.cs ayarları erken okuduğu için değerler servis düzeyinde de kesinleştirilir.
            services.ConfigureDbContext<AppDbContext>(options => options.UseSqlServer(ConnectionString));
            services.Configure<FileStorageOptions>(options => options.RootPath = uploadRoot);
            services.PostConfigure<SecurityOptions>(options =>
            {
                options.Jwt.SigningKey = TestUsers.SigningKey;
                options.Users = TestUsers.All;
            });
        });
    }
}
