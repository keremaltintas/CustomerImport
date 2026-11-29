using CustomerImport.Application.Common;
using CustomerImport.Application.Dtos;
using CustomerImport.Domain.Entities;
using CustomerImport.Domain.Enums;

namespace CustomerImport.Application.Abstractions.Persistence;

public interface IImportErrorRepository
{
    /// <summary>Hatalı kayıtları toplu olarak (bulk) ekler.</summary>
    Task BulkInsertAsync(IReadOnlyList<ImportError> errors, CancellationToken cancellationToken);

    Task<PagedResult<ImportError>> ListAsync(Guid importJobId, ImportErrorQuery query, CancellationToken cancellationToken);

    /// <summary>Bir işleme ait tüm hataları satır sırasına göre bellek dostu şekilde akış olarak döner.</summary>
    IAsyncEnumerable<ImportError> StreamAsync(Guid importJobId, CancellationToken cancellationToken);

    Task<IReadOnlyDictionary<ImportErrorType, long>> CountByTypeAsync(Guid importJobId, CancellationToken cancellationToken);
}
