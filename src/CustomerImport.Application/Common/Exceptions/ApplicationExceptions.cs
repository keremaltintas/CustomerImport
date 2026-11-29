namespace CustomerImport.Application.Common.Exceptions;

/// <summary>Uygulama katmanı istisnalarının tabanı.</summary>
public abstract class AppException(string message) : Exception(message);

/// <summary>İstenen kayıt bulunamadığında fırlatılır (HTTP 404).</summary>
public sealed class NotFoundException(string message) : AppException(message);

/// <summary>Kimlik doğrulama başarısız olduğunda fırlatılır (HTTP 401).</summary>
public sealed class UnauthorizedException(string message) : AppException(message);

/// <summary>Yüklenen dosya boyut, format veya içerik kontrolünden geçemediğinde fırlatılır (HTTP 400).</summary>
public sealed class FileValidationException : AppException
{
    public FileValidationException(string message) : base(message)
    {
        Errors = [message];
    }

    public FileValidationException(IReadOnlyList<string> errors)
        : base(string.Join(" ", errors))
    {
        Errors = errors;
    }

    public IReadOnlyList<string> Errors { get; }
}
