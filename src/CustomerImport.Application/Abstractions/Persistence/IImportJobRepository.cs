using CustomerImport.Application.Common;
using CustomerImport.Application.Dtos;
using CustomerImport.Domain.Entities;
using CustomerImport.Domain.Enums;

namespace CustomerImport.Application.Abstractions.Persistence;

public interface IImportJobRepository
{
    Task AddAsync(ImportJob job, CancellationToken cancellationToken);
    Task UpdateAsync(ImportJob job, CancellationToken cancellationToken);
    Task<ImportJob?> GetByIdAsync(Guid id, CancellationToken cancellationToken);
    Task<ImportJob?> GetByTransactionNumberAsync(string transactionNumber, CancellationToken cancellationToken);
    Task<IReadOnlyList<ImportJob>> GetByStatusAsync(ImportStatus status, CancellationToken cancellationToken);
    Task<PagedResult<ImportJob>> ListAsync(ImportJobQuery query, CancellationToken cancellationToken);
}
