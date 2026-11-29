using CustomerImport.Application.Import.Validation;
using CustomerImport.Domain.Entities;

namespace CustomerImport.Application.Import.Processing;

/// <summary>
/// Tek bir dosyanın işlenmesi sırasında tutulan durum: sayaçlar, dosya içi mükerrer kontrolü
/// için görülen anahtarlar ve veritabanına yazılmayı bekleyen partiler.
/// </summary>
internal sealed class ImportRunState
{
    public long TotalRead { get; set; }
    public long Successful { get; set; }
    public long Failed { get; set; }
    public long Duplicate { get; set; }

    /// <summary>Dosyada görülen müşteri numaraları → ilk görüldüğü satır.</summary>
    public Dictionary<string, long> SeenCustomerNumbers { get; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Dosyada görülen T.C. kimlik numaraları → ilk görüldüğü satır.
    /// 11 haneli numara <see cref="long"/> içine sığdığı için string yerine sayı tutulur;
    /// 1 milyon kayıtta bellek kullanımını önemli ölçüde azaltır.
    /// </summary>
    public Dictionary<long, long> SeenNationalIds { get; } = new();

    public List<PendingCustomer> PendingCustomers { get; } = [];
    public List<ImportError> PendingErrors { get; } = [];
}

/// <summary>Validasyondan geçmiş, veritabanı mükerrer kontrolünü bekleyen kayıt.</summary>
internal sealed record PendingCustomer(long RowNumber, string RawLine, ValidatedCustomer Customer);
