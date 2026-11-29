namespace CustomerImport.Domain.Common;

/// <summary>
/// Domain kuralı ihlal edildiğinde fırlatılan istisna.
/// </summary>
public sealed class DomainException(string message) : Exception(message);
