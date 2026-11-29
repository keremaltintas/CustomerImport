using CustomerImport.Domain.Common;
using CustomerImport.Domain.Enums;

namespace CustomerImport.Domain.Entities;

/// <summary>
/// Aktarılamayan (hatalı veya mükerrer) bir CSV satırı.
/// Hata raporu bu kayıtlardan üretilir.
/// </summary>
public sealed class ImportError : BaseEntity
{
    public const int MaxMessageLength = 2000;
    public const int MaxRawDataLength = 4000;
    public const int MaxKeyLength = 50;

    private ImportError() { } // EF Core için

    public ImportError(
        Guid importJobId,
        long rowNumber,
        ImportErrorType errorType,
        string errorMessage,
        string? customerNumber,
        string? nationalId,
        string? rawData,
        DateTime createdAt)
    {
        if (rowNumber <= 0) throw new DomainException("Satır numarası sıfırdan büyük olmalıdır.");
        if (string.IsNullOrWhiteSpace(errorMessage)) throw new DomainException("Hata açıklaması boş olamaz.");

        ImportJobId = importJobId;
        RowNumber = rowNumber;
        ErrorType = errorType;
        ErrorMessage = Truncate(errorMessage, MaxMessageLength)!;
        CustomerNumber = Truncate(customerNumber, MaxKeyLength);
        NationalId = Truncate(nationalId, MaxKeyLength);
        RawData = Truncate(rawData, MaxRawDataLength);
        CreatedAt = createdAt;
    }

    public Guid ImportJobId { get; private set; }

    /// <summary>Dosyadaki satır numarası (başlık satırı 1. satırdır).</summary>
    public long RowNumber { get; private set; }

    public ImportErrorType ErrorType { get; private set; }

    /// <summary>Hata nedeninin açıklaması. Birden fazla hata " | " ile ayrılır.</summary>
    public string ErrorMessage { get; private set; } = default!;

    public string? CustomerNumber { get; private set; }
    public string? NationalId { get; private set; }

    /// <summary>Satırın ham hali (inceleme ve düzeltme için).</summary>
    public string? RawData { get; private set; }

    public DateTime CreatedAt { get; private set; }

    private static string? Truncate(string? value, int max)
        => value is null || value.Length <= max ? value : value[..max];
}
