using CustomerImport.Application.Abstractions.Persistence;
using CustomerImport.Domain.Enums;
using Microsoft.Extensions.Logging;

namespace CustomerImport.Application.Import.Processing;

public interface IImportJobRecovery
{
    /// <summary>
    /// Uygulama açılışında çağrılır: yarıda kalmış (Processing) işleri Failed yapar ve
    /// kuyruğa tekrar alınması gereken (Pending) işlerin kimliklerini döner.
    /// </summary>
    Task<IReadOnlyList<Guid>> RecoverAsync(CancellationToken cancellationToken);
}

public sealed class ImportJobRecovery(
    IImportJobRepository jobs,
    TimeProvider time,
    ILogger<ImportJobRecovery> logger) : IImportJobRecovery
{
    public async Task<IReadOnlyList<Guid>> RecoverAsync(CancellationToken cancellationToken)
    {
        var interrupted = await jobs.GetByStatusAsync(ImportStatus.Processing, cancellationToken);
        foreach (var job in interrupted)
        {
            job.Fail("İşlem sırasında uygulama beklenmedik şekilde kapandı. Dosyayı tekrar yükleyebilirsiniz; aktarılmış kayıtlar mükerrer olarak atlanacaktır.",
                time.GetUtcNow().UtcDateTime);
            await jobs.UpdateAsync(job, cancellationToken);
            logger.LogWarning("Yarıda kalan aktarım Failed olarak işaretlendi: {TransactionNumber}", job.TransactionNumber);
        }

        var pending = await jobs.GetByStatusAsync(ImportStatus.Pending, cancellationToken);
        return pending.OrderBy(j => j.UploadedAt).Select(j => j.Id).ToList();
    }
}
