namespace CustomerImport.Application.Import.Schema;

/// <summary>
/// CSV satırının kolon adlarıyla eşleştirilmiş, henüz doğrulanmamış hali.
/// Tüm değerler kırpılmış (trim) metin olarak tutulur.
/// </summary>
public sealed class CustomerCsvRecord
{
    public required long RowNumber { get; init; }
    public required string RawLine { get; init; }

    public string CustomerId { get; init; } = string.Empty;
    public string FirstName { get; init; } = string.Empty;
    public string LastName { get; init; } = string.Empty;
    public string NationalId { get; init; } = string.Empty;
    public string Email { get; init; } = string.Empty;
    public string Phone { get; init; } = string.Empty;
    public string BirthDate { get; init; } = string.Empty;
    public string CreatedDate { get; init; } = string.Empty;
}
