using CustomerImport.Application.Abstractions.Queue;
using CustomerImport.Application.Import.Processing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace CustomerImport.Infrastructure.BackgroundJobs;

/// <summary>
/// Kuyruktaki aktarım işlerini sırayla işleyen arka plan servisi.
/// İşler tek tek işlenir; böylece aynı müşterinin eşzamanlı iki dosyadan eklenmesi (yarış durumu)
/// engellenir ve mükerrer kontrolü güvenilir kalır. Her iş kendi DI kapsamında (scope) çalışır.
/// </summary>
public sealed class ImportWorker(
    IImportQueue queue,
    IServiceScopeFactory scopeFactory,
    ILogger<ImportWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await Task.Yield(); // uygulama açılışını bloklama

        await RecoverPendingJobsAsync(stoppingToken);
        logger.LogInformation("Aktarım worker'ı başladı, kuyruk dinleniyor.");

        try
        {
            await foreach (var jobId in queue.DequeueAllAsync(stoppingToken))
            {
                try
                {
                    await using var scope = scopeFactory.CreateAsyncScope();
                    var processor = scope.ServiceProvider.GetRequiredService<IImportProcessor>();
                    await processor.ProcessAsync(jobId, stoppingToken);
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    // Bir işin hatası worker'ı durdurmamalı.
                    logger.LogError(ex, "Aktarım işi işlenirken hata oluştu: {ImportJobId}", jobId);
                }
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            logger.LogInformation("Aktarım worker'ı durduruluyor.");
        }
    }

    private async Task RecoverPendingJobsAsync(CancellationToken stoppingToken)
    {
        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var recovery = scope.ServiceProvider.GetRequiredService<IImportJobRecovery>();
            var pendingIds = await recovery.RecoverAsync(stoppingToken);

            foreach (var id in pendingIds)
                await queue.EnqueueAsync(id, stoppingToken);

            if (pendingIds.Count > 0)
                logger.LogInformation("{Count} bekleyen aktarım işi tekrar kuyruğa alındı.", pendingIds.Count);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "Bekleyen işler kurtarılamadı. Veritabanı bağlantısını kontrol ediniz.");
        }
    }
}
