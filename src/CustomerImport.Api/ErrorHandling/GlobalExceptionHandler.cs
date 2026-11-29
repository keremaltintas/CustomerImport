using CustomerImport.Application.Common.Exceptions;
using CustomerImport.Domain.Common;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace CustomerImport.Api.ErrorHandling;

/// <summary>
/// Tüm yakalanmamış istisnaları RFC 7807 (ProblemDetails) formatında, Türkçe açıklamalarla döner.
/// </summary>
internal sealed class GlobalExceptionHandler(
    IProblemDetailsService problemDetailsService,
    ILogger<GlobalExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        var (status, title) = exception switch
        {
            NotFoundException => (StatusCodes.Status404NotFound, "Kayıt bulunamadı"),
            UnauthorizedException => (StatusCodes.Status401Unauthorized, "Kimlik doğrulama başarısız"),
            FileValidationException => (StatusCodes.Status400BadRequest, "Dosya doğrulama hatası"),
            DomainException => (StatusCodes.Status409Conflict, "İş kuralı ihlali"),
            BadHttpRequestException { StatusCode: StatusCodes.Status413PayloadTooLarge } => (StatusCodes.Status413PayloadTooLarge, "Dosya çok büyük"),
            InvalidDataException => (StatusCodes.Status413PayloadTooLarge, "Dosya çok büyük"),
            BadHttpRequestException bad => (bad.StatusCode, "Geçersiz istek"),
            OperationCanceledException => (499, "İstek iptal edildi"),
            _ => (StatusCodes.Status500InternalServerError, "Sunucu hatası")
        };

        if (status >= 500)
            logger.LogError(exception, "İşlenmeyen hata: {Path}", httpContext.Request.Path);

        var problem = new ProblemDetails
        {
            Status = status,
            Title = title,
            Detail = status >= 500 ? "Beklenmeyen bir hata oluştu. Lütfen daha sonra tekrar deneyiniz." : exception.Message,
            Instance = httpContext.Request.Path
        };

        if (exception is FileValidationException fileValidation)
            problem.Extensions["errors"] = fileValidation.Errors;

        httpContext.Response.StatusCode = status;
        return await problemDetailsService.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            ProblemDetails = problem,
            Exception = exception
        });
    }
}
