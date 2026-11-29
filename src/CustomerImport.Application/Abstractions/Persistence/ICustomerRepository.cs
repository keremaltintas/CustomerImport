using CustomerImport.Application.Common;
using CustomerImport.Application.Dtos;
using CustomerImport.Domain.Entities;

namespace CustomerImport.Application.Abstractions.Persistence;

public interface ICustomerRepository
{
    /// <summary>
    /// Verilen müşteri numaraları ve T.C. kimlik numaralarından veritabanında zaten kayıtlı olanları döner.
    /// Mükerrer kayıt kontrolü için parti bazında çağrılır.
    /// </summary>
    Task<ExistingCustomerKeys> FindExistingKeysAsync(
        IReadOnlyCollection<string> customerNumbers,
        IReadOnlyCollection<string> nationalIds,
        CancellationToken cancellationToken);

    /// <summary>Müşterileri toplu olarak (bulk) ekler.</summary>
    Task BulkInsertAsync(IReadOnlyList<Customer> customers, CancellationToken cancellationToken);

    Task<PagedResult<Customer>> ListAsync(CustomerQuery query, CancellationToken cancellationToken);
    Task<Customer?> GetByCustomerNumberAsync(string customerNumber, CancellationToken cancellationToken);
}

/// <summary>Veritabanında mevcut olan anahtarlar.</summary>
public sealed record ExistingCustomerKeys(IReadOnlySet<string> CustomerNumbers, IReadOnlySet<string> NationalIds)
{
    public static ExistingCustomerKeys Empty { get; } = new(
        new HashSet<string>(StringComparer.OrdinalIgnoreCase),
        new HashSet<string>(StringComparer.Ordinal));
}
