using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace CustomerImport.Infrastructure.Persistence;

public static class DatabaseInitializer
{
    /// <summary>
    /// "Database:AutoMigrate" true ise uygulama açılışında veritabanını hazırlar.
    /// Projede migration varsa uygulanır, yoksa şema modelden oluşturulur.
    /// </summary>
    public static async Task InitializeDatabaseAsync(this IServiceProvider services, IConfiguration configuration)
    {
        if (!configuration.GetValue("Database:AutoMigrate", true)) return;

        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger(nameof(DatabaseInitializer));

        if (db.Database.GetMigrations().Any())
        {
            logger.LogInformation("Veritabanı migration'ları uygulanıyor...");
            await db.Database.MigrateAsync();
        }
        else
        {
            logger.LogInformation("Migration bulunamadı; veritabanı şeması modelden oluşturuluyor...");
            await db.Database.EnsureCreatedAsync();
        }
    }
}
