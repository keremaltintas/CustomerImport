using System.Data;
using CustomerImport.Application.Abstractions.Persistence;
using CustomerImport.Application.Common;
using CustomerImport.Application.Dtos;
using CustomerImport.Domain.Entities;
using CustomerImport.Domain.Enums;
using CustomerImport.Infrastructure.Persistence.Configurations;
using Microsoft.EntityFrameworkCore;

namespace CustomerImport.Infrastructure.Persistence.Repositories;

public sealed class ImportErrorRepository(AppDbContext db, SqlBulkWriter bulkWriter) : IImportErrorRepository
{
    public Task BulkInsertAsync(IReadOnlyList<ImportError> errors, CancellationToken cancellationToken)
    {
        if (errors.Count == 0) return Task.CompletedTask;

        var table = new DataTable();
        table.Columns.Add(nameof(ImportError.Id), typeof(Guid));
        table.Columns.Add(nameof(ImportError.ImportJobId), typeof(Guid));
        table.Columns.Add(nameof(ImportError.RowNumber), typeof(long));
        table.Columns.Add(nameof(ImportError.ErrorType), typeof(string));
        table.Columns.Add(nameof(ImportError.ErrorMessage), typeof(string));
        table.Columns.Add(nameof(ImportError.CustomerNumber), typeof(string));
        table.Columns.Add(nameof(ImportError.NationalId), typeof(string));
        table.Columns.Add(nameof(ImportError.RawData), typeof(string));
        table.Columns.Add(nameof(ImportError.CreatedAt), typeof(DateTime));

        foreach (var e in errors)
        {
            table.Rows.Add(
                e.Id,
                e.ImportJobId,
                e.RowNumber,
                e.ErrorType.ToString(), // EF tarafında enum string olarak saklanıyor
                e.ErrorMessage,
                (object?)e.CustomerNumber ?? DBNull.Value,
                (object?)e.NationalId ?? DBNull.Value,
                (object?)e.RawData ?? DBNull.Value,
                e.CreatedAt);
        }

        return bulkWriter.WriteAsync(Tables.ImportErrors, table, cancellationToken);
    }

    public async Task<PagedResult<ImportError>> ListAsync(Guid importJobId, ImportErrorQuery query, CancellationToken cancellationToken)
    {
        var q = db.ImportErrors.AsNoTracking().Where(e => e.ImportJobId == importJobId);
        if (query.ErrorType is { } type)
            q = q.Where(e => e.ErrorType == type);

        var total = await q.LongCountAsync(cancellationToken);
        var items = await q.OrderBy(e => e.RowNumber)
            .Skip(query.Skip).Take(query.PageSize)
            .ToListAsync(cancellationToken);

        return new PagedResult<ImportError>(items, query.Page, query.PageSize, total);
    }

    public IAsyncEnumerable<ImportError> StreamAsync(Guid importJobId, CancellationToken cancellationToken)
        => db.ImportErrors.AsNoTracking()
            .Where(e => e.ImportJobId == importJobId)
            .OrderBy(e => e.RowNumber)
            .AsAsyncEnumerable();

    public async Task<IReadOnlyDictionary<ImportErrorType, long>> CountByTypeAsync(Guid importJobId, CancellationToken cancellationToken)
    {
        var counts = await db.ImportErrors.AsNoTracking()
            .Where(e => e.ImportJobId == importJobId)
            .GroupBy(e => e.ErrorType)
            .Select(g => new { Type = g.Key, Count = g.LongCount() })
            .ToListAsync(cancellationToken);

        return counts.ToDictionary(x => x.Type, x => x.Count);
    }
}
