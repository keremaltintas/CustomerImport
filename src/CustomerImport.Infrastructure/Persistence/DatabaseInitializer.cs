using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace CustomerImport.Infrastructure.Persistence;

public static class DatabaseInitializer
{
    private const int MaxAttempts = 10;
    private static readonly TimeSpan RetryDelay = TimeSpan.FromSeconds(5);

    /// <summary>
    /// "Database:AutoMigrate" true ise uygulama açılışında bekleyen EF Core migration'larını uygular.
    /// <list type="bullet">
    /// <item>Veritabanı yoksa oluşturulur.</item>
    /// <item>Daha önce migration'sız (EnsureCreated ile) oluşturulmuş bir veritabanı varsa, tablolar
    /// silinmeden ilk migration uygulanmış olarak işaretlenir (baseline).</item>
    /// <item>SQL Server henüz hazır değilse (ör. Docker'da konteyner açılıyorsa) birkaç kez tekrar denenir.</item>
    /// </list>
    /// </summary>
    public static async Task InitializeDatabaseAsync(this IServiceProvider services, IConfiguration configuration)
    {
        if (!configuration.GetValue("Database:AutoMigrate", true)) return;

        var logger = services.GetRequiredService<ILoggerFactory>().CreateLogger(nameof(DatabaseInitializer));

        for (var attempt = 1; ; attempt++)
        {
            try
            {
                await using var scope = services.CreateAsyncScope();
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

                await BaselineLegacyDatabaseAsync(db, logger);

                var pending = (await db.Database.GetPendingMigrationsAsync()).ToList();
                if (pending.Count > 0)
                {
                    logger.LogInformation("Veritabanı migration'ları uygulanıyor: {Migrations}", string.Join(", ", pending));
                    await db.Database.MigrateAsync();
                }

                logger.LogInformation("Veritabanı hazır.");
                return;
            }
            catch (Exception ex) when (attempt < MaxAttempts && IsTransient(ex))
            {
                logger.LogWarning("Veritabanına bağlanılamadı (deneme {Attempt}/{Max}): {Message}. {Delay} sn sonra tekrar denenecek.",
                    attempt, MaxAttempts, ex.Message, RetryDelay.TotalSeconds);
                await Task.Delay(RetryDelay);
            }
        }
    }

    /// <summary>
    /// Migration geçmişi olmayan ama tabloları bulunan (EnsureCreated ile oluşmuş) veritabanını,
    /// ilk migration uygulanmış gibi işaretler. Böylece tablolar tekrar oluşturulmaya çalışılmaz.
    /// </summary>
    private static async Task BaselineLegacyDatabaseAsync(AppDbContext db, ILogger logger)
    {
        if (!await db.Database.CanConnectAsync()) return; // veritabanı yok; Migrate oluşturacak

        var applied = await db.Database.GetAppliedMigrationsAsync();
        if (applied.Any()) return;

        var tableExists = await db.Database
            .SqlQueryRaw<int>("SELECT CASE WHEN OBJECT_ID(N'dbo.ImportJobs', N'U') IS NULL THEN 0 ELSE 1 END AS [Value]")
            .SingleAsync();
        if (tableExists == 0) return;

        var firstMigration = db.Database.GetMigrations().First();
        var history = db.GetService<IHistoryRepository>();

        await db.Database.ExecuteSqlRawAsync(history.GetCreateIfNotExistsScript());
        await db.Database.ExecuteSqlRawAsync(history.GetInsertScript(new HistoryRow(firstMigration, ProductInfo.GetVersion())));

        logger.LogWarning("Migration geçmişi olmayan mevcut veritabanı bulundu; '{Migration}' uygulanmış olarak işaretlendi.", firstMigration);
    }

    private static bool IsTransient(Exception ex)
        => ex is Microsoft.Data.SqlClient.SqlException or TimeoutException or InvalidOperationException
           || ex.InnerException is Microsoft.Data.SqlClient.SqlException;
}
