using CustomerImport.Application.Abstractions.Csv;
using CustomerImport.Application.Common.Exceptions;

namespace CustomerImport.Application.Import.Schema;

/// <summary>
/// Müşteri CSV dosyasının beklenen kolonları.
/// Kolon sırası serbesttir; başlıklar büyük/küçük harf, boşluk, alt çizgi ve tireden bağımsız eşleştirilir
/// (ör. "Customer ID", "customer_id", "CustomerId" aynı kabul edilir).
/// </summary>
public static class CustomerCsvSchema
{
    public const string CustomerId = "Customer ID";
    public const string FirstName = "First Name";
    public const string LastName = "Last Name";
    public const string NationalId = "National ID";
    public const string Email = "Email";
    public const string Phone = "Phone";
    public const string BirthDate = "Birth Date";
    public const string CreatedDate = "Created Date";

    public static IReadOnlyList<string> Columns { get; } =
        [CustomerId, FirstName, LastName, NationalId, Email, Phone, BirthDate, CreatedDate];

    /// <summary>Başlık satırından kolon eşlemesi oluşturur. Eksik kolon varsa hata fırlatır.</summary>
    public static CsvColumnMap CreateMap(IReadOnlyList<string> headerFields)
    {
        ArgumentNullException.ThrowIfNull(headerFields);

        if (headerFields.Any(f => f.Contains('\0')))
            throw new FileValidationException("Dosya metin tabanlı bir CSV dosyası değil.");

        var normalized = headerFields.Select(Normalize).ToArray();
        var indexes = new Dictionary<string, int>(StringComparer.Ordinal);
        var missing = new List<string>();
        var duplicated = new List<string>();

        foreach (var column in Columns)
        {
            var key = Normalize(column);
            var matches = normalized.Select((h, i) => (h, i)).Where(x => x.h == key).ToList();
            switch (matches.Count)
            {
                case 0: missing.Add(column); break;
                case > 1: duplicated.Add(column); break;
                default: indexes[column] = matches[0].i; break;
            }
        }

        var errors = new List<string>();
        if (missing.Count > 0)
            errors.Add($"Dosyada zorunlu kolon(lar) eksik: {string.Join(", ", missing)}.");
        if (duplicated.Count > 0)
            errors.Add($"Dosyada birden fazla kez tanımlanmış kolon(lar) var: {string.Join(", ", duplicated)}.");
        if (errors.Count > 0)
        {
            errors.Add($"Beklenen başlık: {string.Join(",", Columns)}");
            throw new FileValidationException(errors);
        }

        return new CsvColumnMap(indexes, headerFields.Count);
    }

    private static string Normalize(string header)
    {
        Span<char> buffer = stackalloc char[Math.Min(header.Length, 256)];
        var length = 0;
        foreach (var c in header)
        {
            if (length == buffer.Length) break;
            if (c is ' ' or '_' or '-' or '.' or '﻿' or '"' || char.IsWhiteSpace(c)) continue;
            buffer[length++] = char.ToLowerInvariant(c);
        }
        return new string(buffer[..length]);
    }
}

/// <summary>
/// Başlık satırından oluşturulan kolon → indeks eşlemesi.
/// </summary>
public sealed class CsvColumnMap
{
    private readonly int _customerId, _firstName, _lastName, _nationalId, _email, _phone, _birthDate, _createdDate;

    internal CsvColumnMap(IReadOnlyDictionary<string, int> indexes, int columnCount)
    {
        ColumnCount = columnCount;
        _customerId = indexes[CustomerCsvSchema.CustomerId];
        _firstName = indexes[CustomerCsvSchema.FirstName];
        _lastName = indexes[CustomerCsvSchema.LastName];
        _nationalId = indexes[CustomerCsvSchema.NationalId];
        _email = indexes[CustomerCsvSchema.Email];
        _phone = indexes[CustomerCsvSchema.Phone];
        _birthDate = indexes[CustomerCsvSchema.BirthDate];
        _createdDate = indexes[CustomerCsvSchema.CreatedDate];
    }

    /// <summary>Başlık satırındaki kolon sayısı.</summary>
    public int ColumnCount { get; }

    /// <summary>
    /// CSV satırını kayda dönüştürür. Kolon sayısı başlıkla uyuşmuyorsa false döner.
    /// </summary>
    public bool TryCreateRecord(CsvRow row, out CustomerCsvRecord? record, out string? error)
    {
        if (row.Fields.Length != ColumnCount)
        {
            record = null;
            error = $"Kolon sayısı hatalı: beklenen {ColumnCount}, bulunan {row.Fields.Length}.";
            return false;
        }

        var f = row.Fields;
        record = new CustomerCsvRecord
        {
            RowNumber = row.LineNumber,
            RawLine = row.RawLine,
            CustomerId = f[_customerId].Trim(),
            FirstName = f[_firstName].Trim(),
            LastName = f[_lastName].Trim(),
            NationalId = f[_nationalId].Trim(),
            Email = f[_email].Trim(),
            Phone = f[_phone].Trim(),
            BirthDate = f[_birthDate].Trim(),
            CreatedDate = f[_createdDate].Trim()
        };
        error = null;
        return true;
    }
}
