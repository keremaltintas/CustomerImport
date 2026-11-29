using CustomerImport.Application.Common;
using CustomerImport.Domain.Entities;

namespace CustomerImport.Application.Dtos;

/// <summary>Müşteri kaydı.</summary>
public sealed record CustomerDto(
    Guid Id,
    string CustomerNumber,
    string FirstName,
    string LastName,
    string NationalId,
    string Email,
    string? Phone,
    DateOnly BirthDate,
    DateTime RegisteredAt,
    Guid SourceImportJobId,
    DateTime ImportedAt)
{
    public static CustomerDto From(Customer c) => new(
        c.Id, c.CustomerNumber, c.FirstName, c.LastName, c.NationalId, c.Email,
        c.Phone, c.BirthDate, c.RegisteredAt, c.SourceImportJobId, c.ImportedAt);
}

/// <summary>Müşteri listesi filtreleri.</summary>
public sealed record CustomerQuery : PageRequest
{
    /// <summary>Müşteri no, T.C. kimlik no, e-posta, ad veya soyadında arama.</summary>
    public string? Search { get; init; }

    /// <summary>Belirli bir aktarım işlemiyle gelen müşteriler.</summary>
    public Guid? ImportJobId { get; init; }
}
