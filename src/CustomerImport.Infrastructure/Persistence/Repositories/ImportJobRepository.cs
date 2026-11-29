using CustomerImport.Application.Abstractions.Persistence;
using CustomerImport.Application.Common;
using CustomerImport.Application.Dtos;
using CustomerImport.Domain.Entities;
using CustomerImport.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace CustomerImport.Infrastructure.Persistence.Repositories;

public sealed class ImportJobRepository(AppDbContext db) : IImportJobRepository
{
    public async Task AddAsync(ImportJob job, CancellationToken cancellationToken)
    {
        db.ImportJobs.Add(job);
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task UpdateAsync(ImportJob job, CancellationToken cancellationToken)
    {
        if (db.Entry(job).State == EntityState.Detached)
            db.ImportJobs.Update(job);

        await db.SaveChangesAsync(cancellationToken);
    }

    public Task<ImportJob?> GetByIdAsync(Guid id, CancellationToken cancellationToken)
        => db.ImportJobs.FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

    public Task<ImportJob?> GetByTransactionNumberAsync(string transactionNumber, CancellationToken cancellationToken)
        => db.ImportJobs.FirstOrDefaultAsync(x => x.TransactionNumber == transactionNumber, cancellationToken);

    public async Task<IReadOnlyList<ImportJob>> GetByStatusAsync(ImportStatus status, CancellationToken cancellationToken)
        => await db.ImportJobs.Where(x => x.Status == status).ToListAsync(cancellationToken);

    public async Task<PagedResult<ImportJob>> ListAsync(ImportJobQuery query, CancellationToken cancellationToken)
    {
        var q = db.ImportJobs.AsNoTracking().AsQueryable();

        if (query.Status is { } status)
            q = q.Where(x => x.Status == status);
        if (!string.IsNullOrWhiteSpace(query.FileName))
            q = q.Where(x => x.FileName.Contains(query.FileName));
        if (query.UploadedFrom is { } from)
            q = q.Where(x => x.UploadedAt >= from);
        if (query.UploadedTo is { } to)
            q = q.Where(x => x.UploadedAt <= to);

        var total = await q.LongCountAsync(cancellationToken);
        var items = await q.OrderByDescending(x => x.UploadedAt)
            .Skip(query.Skip).Take(query.PageSize)
            .ToListAsync(cancellationToken);

        return new PagedResult<ImportJob>(items, query.Page, query.PageSize, total);
    }
}
