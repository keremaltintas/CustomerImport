using System.Data;
using CustomerImport.Application.Abstractions.Persistence;
using CustomerImport.Application.Common;
using CustomerImport.Application.Dtos;
using CustomerImport.Domain.Entities;
using CustomerImport.Infrastructure.Persistence.Configurations;
using Microsoft.EntityFrameworkCore;

namespace CustomerImport.Infrastructure.Persistence.Repositories;

public sealed class CustomerRepository(AppDbContext db, SqlBulkWriter bulkWriter) : ICustomerRepository
{
    /// <summary>
    /// SQL Server'ın 2100 parametre sınırını aşmamak için IN sorguları bu büyüklükte parçalanır.
    /// </summary>
    private const int LookupChunkSize = 1000;

    public async Task<ExistingCustomerKeys> FindExistingKeysAsync(
        IReadOnlyCollection<string> customerNumbers,
        IReadOnlyCollection<string> nationalIds,
        CancellationToken cancellationToken)
    {
        var existingCustomerNumbers = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var existingNationalIds = new HashSet<string>(StringComparer.Ordinal);

        foreach (var chunk in customerNumbers.Distinct(StringComparer.OrdinalIgnoreCase).Chunk(LookupChunkSize))
        {
            var keys = chunk.ToList(); // List.Contains: EF Core tarafından IN (...) olarak çevrilir
            var found = await db.Customers.AsNoTracking()
                .Where(c => keys.Contains(c.CustomerNumber))
                .Select(c => c.CustomerNumber)
                .ToListAsync(cancellationToken);
            existingCustomerNumbers.UnionWith(found);
        }

        foreach (var chunk in nationalIds.Distinct(StringComparer.Ordinal).Chunk(LookupChunkSize))
        {
            var keys = chunk.ToList();
            var found = await db.Customers.AsNoTracking()
                .Where(c => keys.Contains(c.NationalId))
                .Select(c => c.NationalId)
                .ToListAsync(cancellationToken);
            existingNationalIds.UnionWith(found.Select(x => x.Trim()));
        }

        return new ExistingCustomerKeys(existingCustomerNumbers, existingNationalIds);
    }

    public Task BulkInsertAsync(IReadOnlyList<Customer> customers, CancellationToken cancellationToken)
    {
        if (customers.Count == 0) return Task.CompletedTask;

        var table = new DataTable();
        table.Columns.Add(nameof(Customer.Id), typeof(Guid));
        table.Columns.Add(nameof(Customer.CustomerNumber), typeof(string));
        table.Columns.Add(nameof(Customer.FirstName), typeof(string));
        table.Columns.Add(nameof(Customer.LastName), typeof(string));
        table.Columns.Add(nameof(Customer.NationalId), typeof(string));
        table.Columns.Add(nameof(Customer.Email), typeof(string));
        table.Columns.Add(nameof(Customer.Phone), typeof(string));
        table.Columns.Add(nameof(Customer.BirthDate), typeof(DateTime));
        table.Columns.Add(nameof(Customer.RegisteredAt), typeof(DateTime));
        table.Columns.Add(nameof(Customer.SourceImportJobId), typeof(Guid));
        table.Columns.Add(nameof(Customer.ImportedAt), typeof(DateTime));

        foreach (var c in customers)
        {
            table.Rows.Add(
                c.Id,
                c.CustomerNumber,
                c.FirstName,
                c.LastName,
                c.NationalId,
                c.Email,
                (object?)c.Phone ?? DBNull.Value,
                c.BirthDate.ToDateTime(TimeOnly.MinValue),
                c.RegisteredAt,
                c.SourceImportJobId,
                c.ImportedAt);
        }

        return bulkWriter.WriteAsync(Tables.Customers, table, cancellationToken);
    }

    public async Task<PagedResult<Customer>> ListAsync(CustomerQuery query, CancellationToken cancellationToken)
    {
        var q = db.Customers.AsNoTracking().AsQueryable();

        if (query.ImportJobId is { } jobId)
            q = q.Where(c => c.SourceImportJobId == jobId);

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var s = query.Search.Trim();
            q = q.Where(c =>
                c.CustomerNumber == s ||
                c.NationalId == s ||
                c.Email == s ||
                c.FirstName.StartsWith(s) ||
                c.LastName.StartsWith(s));
        }

        var total = await q.LongCountAsync(cancellationToken);
        var items = await q.OrderBy(c => c.CustomerNumber)
            .Skip(query.Skip).Take(query.PageSize)
            .ToListAsync(cancellationToken);

        return new PagedResult<Customer>(items, query.Page, query.PageSize, total);
    }

    public Task<Customer?> GetByCustomerNumberAsync(string customerNumber, CancellationToken cancellationToken)
        => db.Customers.AsNoTracking().FirstOrDefaultAsync(c => c.CustomerNumber == customerNumber, cancellationToken);
}
