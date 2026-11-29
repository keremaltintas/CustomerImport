using CustomerImport.Domain.Common;

namespace CustomerImport.Domain.Entities;

/// <summary>
/// Merkezi veritabanındaki müşteri kaydı.
/// Müşteri numarası ve T.C. kimlik numarası benzersizdir.
/// </summary>
public sealed class Customer : BaseEntity
{
    private Customer() { } // EF Core için

    public Customer(
        string customerNumber,
        string firstName,
        string lastName,
        string nationalId,
        string email,
        string? phone,
        DateOnly birthDate,
        DateTime registeredAt,
        Guid sourceImportJobId,
        DateTime importedAt)
    {
        if (string.IsNullOrWhiteSpace(customerNumber)) throw new DomainException("Müşteri numarası boş olamaz.");
        if (string.IsNullOrWhiteSpace(firstName)) throw new DomainException("Ad boş olamaz.");
        if (string.IsNullOrWhiteSpace(lastName)) throw new DomainException("Soyad boş olamaz.");
        if (string.IsNullOrWhiteSpace(nationalId)) throw new DomainException("T.C. kimlik numarası boş olamaz.");
        if (string.IsNullOrWhiteSpace(email)) throw new DomainException("E-posta boş olamaz.");

        CustomerNumber = customerNumber;
        FirstName = firstName;
        LastName = lastName;
        NationalId = nationalId;
        Email = email;
        Phone = phone;
        BirthDate = birthDate;
        RegisteredAt = registeredAt;
        SourceImportJobId = sourceImportJobId;
        ImportedAt = importedAt;
    }

    /// <summary>Kaynak sistemdeki müşteri numarası (CSV: Customer ID).</summary>
    public string CustomerNumber { get; private set; } = default!;
    public string FirstName { get; private set; } = default!;
    public string LastName { get; private set; } = default!;
    public string NationalId { get; private set; } = default!;
    public string Email { get; private set; } = default!;
    public string? Phone { get; private set; }
    public DateOnly BirthDate { get; private set; }

    /// <summary>Kaynak sistemdeki kayıt tarihi (CSV: Created Date).</summary>
    public DateTime RegisteredAt { get; private set; }

    /// <summary>Kaydın hangi aktarım işlemiyle geldiği.</summary>
    public Guid SourceImportJobId { get; private set; }

    /// <summary>Kaydın merkezi veritabanına aktarıldığı an.</summary>
    public DateTime ImportedAt { get; private set; }
}
