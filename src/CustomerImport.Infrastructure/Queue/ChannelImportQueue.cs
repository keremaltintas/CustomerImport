using System.Threading.Channels;
using CustomerImport.Application.Abstractions.Queue;

namespace CustomerImport.Infrastructure.Queue;

/// <summary>
/// <see cref="Channel{T}"/> tabanlı, bellek içi, thread-safe iş kuyruğu.
/// Kuyrukta yalnızca iş kimliği tutulur; işin kendisi veritabanında (Pending) kalıcıdır.
/// Uygulama yeniden başlarsa bekleyen işler <c>ImportWorker</c> tarafından veritabanından tekrar kuyruğa alınır.
/// Birden fazla sunucu çalıştırılacaksa bu sınıf RabbitMQ / Azure Service Bus uygulamasıyla değiştirilmelidir.
/// </summary>
public sealed class ChannelImportQueue : IImportQueue
{
    private readonly Channel<Guid> _channel = Channel.CreateUnbounded<Guid>(new UnboundedChannelOptions
    {
        SingleReader = true,
        SingleWriter = false
    });

    public ValueTask EnqueueAsync(Guid importJobId, CancellationToken cancellationToken)
        => _channel.Writer.WriteAsync(importJobId, cancellationToken);

    public IAsyncEnumerable<Guid> DequeueAllAsync(CancellationToken cancellationToken)
        => _channel.Reader.ReadAllAsync(cancellationToken);
}
