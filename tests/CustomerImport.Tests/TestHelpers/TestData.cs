using CustomerImport.Application.Import.Schema;

namespace CustomerImport.Tests.TestHelpers;

internal sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
{
    public static FixedTimeProvider Default { get; } = new(new DateTimeOffset(2026, 11, 29, 10, 0, 0, TimeSpan.Zero));

    public override DateTimeOffset GetUtcNow() => utcNow;
}

internal static class TestData
{
    public const string Header = "Customer ID,First Name,Last Name,National ID,Email,Phone,Birth Date,Created Date";

    /// <summary>İlk 9 haneden algoritmaya uygun geçerli bir T.C. kimlik numarası üretir.</summary>
    public static string NationalId(int seed)
    {
        var first9 = (100_000_000 + Math.Abs(seed) % 900_000_000).ToString();
        var d = first9.Select(c => c - '0').ToArray();
        var odd = d[0] + d[2] + d[4] + d[6] + d[8];
        var even = d[1] + d[3] + d[5] + d[7];
        var tenth = ((odd * 7 - even) % 10 + 10) % 10;
        var eleventh = (d.Sum() + tenth) % 10;
        return $"{first9}{tenth}{eleventh}";
    }

    public static string Row(string customerId, string nationalId, string email = "ali.veli@example.com",
        string firstName = "Ali", string lastName = "Veli", string phone = "05321234567",
        string birthDate = "1990-05-15", string createdDate = "2024-01-10 09:30:00")
        => $"{customerId},{firstName},{lastName},{nationalId},{email},{phone},{birthDate},{createdDate}";

    public static CustomerCsvRecord Record(
        string customerId = "C-1",
        string firstName = "Ayşe",
        string lastName = "Yılmaz",
        string? nationalId = null,
        string email = "ayse@example.com",
        string phone = "0532 123 45 67",
        string birthDate = "15.05.1990",
        string createdDate = "2024-01-10")
        => new()
        {
            RowNumber = 2,
            RawLine = "raw",
            CustomerId = customerId,
            FirstName = firstName,
            LastName = lastName,
            NationalId = nationalId ?? NationalId(1),
            Email = email,
            Phone = phone,
            BirthDate = birthDate,
            CreatedDate = createdDate
        };
}
