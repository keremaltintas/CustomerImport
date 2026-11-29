namespace CustomerImport.Application.Abstractions.Queue;

/// <summary>
/// İşlenmeyi bekleyen aktarım işlerinin kuyruğu.
/// Varsayılan uygulama bellek içi <c>Channel</c>'dır; RabbitMQ, Azure Service Bus vb. ile değiştirilebilir.
/// </summary>
public interface IImportQueue
{
    ValueTask EnqueueAsync(Guid importJobId, CancellationToken cancellationToken);

    IAsyncEnumerable<Guid> DequeueAllAsync(CancellationToken cancellationToken);
}
