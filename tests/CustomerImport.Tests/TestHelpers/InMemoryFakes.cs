using System.Runtime.CompilerServices;
using System.Text;
using CustomerImport.Application.Abstractions.Persistence;
using CustomerImport.Application.Abstractions.Queue;
using CustomerImport.Application.Abstractions.Storage;
using CustomerImport.Application.Common;
using CustomerImport.Application.Dtos;
using CustomerImport.Domain.Entities;
using CustomerImport.Domain.Enums;

namespace CustomerImport.Tests.TestHelpers;

internal sealed class InMemoryImportJobRepository : IImportJobRepository
{
    public Dictionary<Guid, ImportJob> Jobs { get; } = [];
    public int UpdateCount { get; private set; }

    public Task AddAsync(ImportJob job, CancellationToken ct) { Jobs[job.Id] = job; return Task.CompletedTask; }
    public Task UpdateAsync(ImportJob job, CancellationToken ct) { Jobs[job.Id] = job; UpdateCount++; return Task.CompletedTask; }
    public Task<ImportJob?> GetByIdAsync(Guid id, CancellationToken ct) => Task.FromResult(Jobs.GetValueOrDefault(id));

    public Task<ImportJob?> GetByTransactionNumberAsync(string transactionNumber, CancellationToken ct)
        => Task.FromResult(Jobs.Values.FirstOrDefault(j => j.TransactionNumber == transactionNumber));

    public Task<IReadOnlyList<ImportJob>> GetByStatusAsync(ImportStatus status, CancellationToken ct)
        => Task.FromResult<IReadOnlyList<ImportJob>>(Jobs.Values.Where(j => j.Status == status).ToList());

    public Task<PagedResult<ImportJob>> ListAsync(ImportJobQuery query, CancellationToken ct)
    {
        var items = Jobs.Values.OrderByDescending(j => j.UploadedAt).Skip(query.Skip).Take(query.PageSize).ToList();
        return Task.FromResult(new PagedResult<ImportJob>(items, query.Page, query.PageSize, Jobs.Count));
    }
}

internal sealed class InMemoryCustomerRepository : ICustomerRepository
{
    public List<Customer> Customers { get; } = [];
    public int BulkInsertCalls { get; private set; }

    public Task<ExistingCustomerKeys> FindExistingKeysAsync(IReadOnlyCollection<string> customerNumbers, IReadOnlyCollection<string> nationalIds, CancellationToken ct)
    {
        var cn = new HashSet<string>(Customers.Select(c => c.CustomerNumber).Intersect(customerNumbers, StringComparer.OrdinalIgnoreCase), StringComparer.OrdinalIgnoreCase);
        var nid = new HashSet<string>(Customers.Select(c => c.NationalId).Intersect(nationalIds), StringComparer.Ordinal);
        return Task.FromResult(new ExistingCustomerKeys(cn, nid));
    }

    public Task BulkInsertAsync(IReadOnlyList<Customer> customers, CancellationToken ct)
    {
        // Gerçek veritabanındaki benzersiz indeksi taklit et
        foreach (var c in customers)
        {
            if (Customers.Any(x => string.Equals(x.CustomerNumber, c.CustomerNumber, StringComparison.OrdinalIgnoreCase) || x.NationalId == c.NationalId))
                throw new InvalidOperationException($"Benzersiz indeks ihlali: {c.CustomerNumber}");
        }

        if (customers.Count > 0) BulkInsertCalls++;
        Customers.AddRange(customers);
        return Task.CompletedTask;
    }

    public Task<PagedResult<Customer>> ListAsync(CustomerQuery query, CancellationToken ct)
        => Task.FromResult(new PagedResult<Customer>(Customers.Skip(query.Skip).Take(query.PageSize).ToList(), query.Page, query.PageSize, Customers.Count));

    public Task<Customer?> GetByCustomerNumberAsync(string customerNumber, CancellationToken ct)
        => Task.FromResult(Customers.FirstOrDefault(c => c.CustomerNumber == customerNumber));

    public void Seed(string customerNumber, string nationalId)
        => Customers.Add(new Customer(customerNumber, "Mevcut", "Müşteri", nationalId, "mevcut@example.com", null,
            new DateOnly(1980, 1, 1), new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc), Guid.NewGuid(), DateTime.UtcNow));
}

internal sealed class InMemoryImportErrorRepository : IImportErrorRepository
{
    public List<ImportError> Errors { get; } = [];

    public Task BulkInsertAsync(IReadOnlyList<ImportError> errors, CancellationToken ct) { Errors.AddRange(errors); return Task.CompletedTask; }

    public Task<PagedResult<ImportError>> ListAsync(Guid importJobId, ImportErrorQuery query, CancellationToken ct)
    {
        var q = Errors.Where(e => e.ImportJobId == importJobId && (query.ErrorType == null || e.ErrorType == query.ErrorType)).OrderBy(e => e.RowNumber).ToList();
        return Task.FromResult(new PagedResult<ImportError>(q.Skip(query.Skip).Take(query.PageSize).ToList(), query.Page, query.PageSize, q.Count));
    }

    public async IAsyncEnumerable<ImportError> StreamAsync(Guid importJobId, [EnumeratorCancellation] CancellationToken ct)
    {
        foreach (var e in Errors.Where(e => e.ImportJobId == importJobId).OrderBy(e => e.RowNumber))
        {
            await Task.Yield();
            yield return e;
        }
    }

    public Task<IReadOnlyDictionary<ImportErrorType, long>> CountByTypeAsync(Guid importJobId, CancellationToken ct)
        => Task.FromResult<IReadOnlyDictionary<ImportErrorType, long>>(
            Errors.Where(e => e.ImportJobId == importJobId).GroupBy(e => e.ErrorType).ToDictionary(g => g.Key, g => (long)g.Count()));
}

internal sealed class InMemoryFileStorage : IFileStorage
{
    public Dictionary<string, byte[]> Files { get; } = [];

    public string Add(string content)
    {
        var path = $"mem://{Guid.NewGuid():N}.csv";
        Files[path] = Encoding.UTF8.GetBytes(content);
        return path;
    }

    public async Task<string> SaveAsync(Stream content, string originalFileName, CancellationToken ct)
    {
        using var ms = new MemoryStream();
        await content.CopyToAsync(ms, ct);
        var path = $"mem://{Guid.NewGuid():N}{Path.GetExtension(originalFileName)}";
        Files[path] = ms.ToArray();
        return path;
    }

    public Stream OpenRead(string storedPath) => new MemoryStream(Files[storedPath], writable: false);

    public void Delete(string storedPath) => Files.Remove(storedPath);
}

internal sealed class InMemoryImportQueue : IImportQueue
{
    public List<Guid> Items { get; } = [];

    public ValueTask EnqueueAsync(Guid importJobId, CancellationToken ct) { Items.Add(importJobId); return ValueTask.CompletedTask; }

    public async IAsyncEnumerable<Guid> DequeueAllAsync([EnumeratorCancellation] CancellationToken ct)
    {
        foreach (var id in Items.ToList())
        {
            await Task.Yield();
            yield return id;
        }
    }
}
