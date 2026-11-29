using CustomerImport.Application.Import.Schema;
using CustomerImport.Application.Import.Validation.Rules;

namespace CustomerImport.Application.Import.Validation;

public interface ICustomerRecordValidator
{
    CustomerValidationResult Validate(CustomerCsvRecord record);
}

/// <summary>
/// Kayıtları sıralı kurallar zincirinden geçirir. Tüm kurallar çalıştırılır,
/// böylece bir satırdaki bütün hatalar tek seferde raporlanır.
/// </summary>
public sealed class CustomerRecordValidator : ICustomerRecordValidator
{
    private readonly RecordValidationRule[] _rules;
    private readonly TimeProvider _timeProvider;

    public CustomerRecordValidator(IEnumerable<RecordValidationRule> rules, TimeProvider timeProvider)
    {
        _rules = rules.OrderBy(r => r.Order).ToArray();
        _timeProvider = timeProvider;
    }

    public CustomerValidationResult Validate(CustomerCsvRecord record)
    {
        ArgumentNullException.ThrowIfNull(record);

        var context = new RecordValidationContext(_timeProvider.GetUtcNow().UtcDateTime);
        foreach (var rule in _rules)
            rule.Validate(record, context);

        if (context.HasErrors)
            return CustomerValidationResult.Invalid(context.Errors);

        return CustomerValidationResult.Valid(new ValidatedCustomer(
            CustomerNumber: record.CustomerId,
            FirstName: record.FirstName,
            LastName: record.LastName,
            NationalId: record.NationalId,
            Email: context.NormalizedEmail ?? record.Email,
            Phone: context.NormalizedPhone,
            BirthDate: context.BirthDate!.Value,
            RegisteredAt: context.RegisteredAt!.Value));
    }
}

/// <summary>Validasyondan geçmiş, normalize edilmiş müşteri bilgisi.</summary>
public sealed record ValidatedCustomer(
    string CustomerNumber,
    string FirstName,
    string LastName,
    string NationalId,
    string Email,
    string? Phone,
    DateOnly BirthDate,
    DateTime RegisteredAt);

public sealed class CustomerValidationResult
{
    private CustomerValidationResult(bool isValid, IReadOnlyList<string> errors, ValidatedCustomer? customer)
    {
        IsValid = isValid;
        Errors = errors;
        Customer = customer;
    }

    public bool IsValid { get; }
    public IReadOnlyList<string> Errors { get; }
    public ValidatedCustomer? Customer { get; }

    public static CustomerValidationResult Valid(ValidatedCustomer customer) => new(true, [], customer);
    public static CustomerValidationResult Invalid(IReadOnlyList<string> errors) => new(false, errors.ToArray(), null);
}

/// <summary>Varsayılan kural seti.</summary>
public static class DefaultValidationRules
{
    public static IReadOnlyList<RecordValidationRule> Create() =>
    [
        new RequiredFieldsRule(),
        new CustomerNumberRule(),
        new NameRule(),
        new NationalIdRule(),
        new EmailRule(),
        new PhoneRule(),
        new BirthDateRule(),
        new RegisteredDateRule()
    ];
}
